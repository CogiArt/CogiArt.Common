// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.Tests.Architecture;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.Accounts;
using Microsoft.AspNetCore.Routing;
using System.Text.RegularExpressions;
using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Source;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Auth.OwnProof;
using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Outgoing;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.McpClient;
using CogiArt.Common.Api.Tests.Devices;
using CogiArt.Common.Api.McpClient.Endpoints;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Devices.Endpoints;
using CogiArt.Common.Api.Devices;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.AppLink;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

[TestFixture]
[NonParallelizable]
public class OwnProofTests
{
    private const string Providers = "/" + LlmRoutes.Providers;
    private const string Provider = Providers + "/cloud";
    private const string Codes = "/" + AppLinkRoutes.Codes;
    private const string Clients = "/" + AppLinkRoutes.Clients;
    private const string Enrolment = "/api/session/totp/enrolment";
    private const string Confirm = "/api/session/totp";
    private const string Address = "https://ai.example.com/v1/";
    private const string Refused = "X-Test-Refuse";
    private static readonly DateTimeOffset Start = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);

    private const string PairingCode = "/api/devices/pairing-code";
    private const string McpTokens = "/api/mcp/tokens";
    private const string McpConnections = "/api/mcp-client/connections";
    private const string McpPolicy = "/api/mcp-client/tools/6f9619ff-8b86-d011-b42d-00c04fc964ff/policy";
    private const string SessionPrefix = "/api/session/";

    private delegate Task<AuthTestHost> Starter(
        bool ownProof, bool mapSignIn, Action<WebApplication>? map, bool linked);

    private readonly LogCapture _logs = new();
    private AuthTestHost? _host;
    private ManualTimeProvider _time = null!;
    private byte[] _secret = [];
    private string _cookie = string.Empty;

    [SetUp]
    public Task SetUp()
    {
        _time = new ManualTimeProvider(Start);
        _secret = [];
        return TestDatabase.ResetAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        if (_host is not null)
        {
            await _host.DisposeAsync();
            _host = null;
        }
    }

    [Test]
    public async Task A_request_without_a_proof_asks_for_one_even_in_a_fresh_session()
    {
        await EnrolledAsync();

        var answer = await SendAsync(HttpMethod.Post, Codes, new { });

        ShouldAsk(answer, HttpStatusCode.Forbidden);
        (await CountAsync("app_link_client")).ShouldBe(0);
    }

    [Test]
    public async Task A_right_proof_does_exactly_this_request_once_and_leaves_the_sign_in_time()
    {
        await EnrolledAsync();
        var before = await SignedInAtAsync();
        var proof = Proof(AuthTestHost.Password, NextCode());

        var first = await SendAsync(HttpMethod.Post, Codes, new { }, proof);
        var again = await SendAsync(HttpMethod.Post, Codes, new { }, proof);

        first.StatusCode.ShouldBe(HttpStatusCode.OK, await first.Content.ReadAsStringAsync());
        ShouldAsk(again, HttpStatusCode.UnprocessableEntity);
        (await again.Content.ReadAsStringAsync()).ShouldContain(OwnProofTexts.CodeUsedTitle);
        (await CountAsync("auth_throttle WHERE key LIKE 'stepup:session:%'")).ShouldBe(1);
        (await SignedInAtAsync()).ShouldBe(before);
        (await CountAsync("sign_in_event WHERE kind = 10001 AND outcome = 0")).ShouldBeGreaterThan(0);
    }

    [Test]
    public async Task Two_requests_with_one_code_at_the_same_time_have_one_effect()
    {
        await EnrolledAsync();
        var proof = Proof(AuthTestHost.Password, NextCode());

        var answers = await Task.WhenAll(
            SendAsync(HttpMethod.Post, Codes, new { }, proof), SendAsync(HttpMethod.Post, Codes, new { }, proof));

        answers.Count(answer => answer.IsSuccessStatusCode).ShouldBe(1);
        (await answers.Single(answer => !answer.IsSuccessStatusCode).Content.ReadAsStringAsync())
            .ShouldContain(OwnProofTexts.CodeUsedTitle);
    }

    [Test]
    public async Task A_used_code_is_named_only_after_the_right_password()
    {
        await EnrolledAsync();
        var code = NextCode();
        await SendAsync(HttpMethod.Post, Codes, new { }, Proof(AuthTestHost.Password, code));

        var answer = await SendAsync(HttpMethod.Post, Codes, new { }, Proof("wrong password here", code));

        ShouldAsk(answer, HttpStatusCode.UnprocessableEntity);
        (await answer.Content.ReadAsStringAsync()).ShouldNotContain(OwnProofTexts.CodeUsedTitle);
    }

    [TestCase("wrong password here", null)]
    [TestCase(AuthTestHost.Password, "000000")]
    public async Task A_wrong_password_or_code_is_refused_and_counted(string password, string? code)
    {
        await EnrolledAsync();

        var answer = await SendAsync(HttpMethod.Post, Codes, new { }, Proof(password, code ?? NextCode()));

        ShouldAsk(answer, HttpStatusCode.UnprocessableEntity);
        (await CountAsync("auth_throttle WHERE key LIKE 'stepup:session:%'")).ShouldBe(1);
        (await CountAsync("app_link_client")).ShouldBe(0);
    }

    [TestCase("KcProof !!!")]
    [TestCase("KcProof")]
    [TestCase("kcprooftoolong")]
    public async Task An_unreadable_or_oversized_proof_is_refused_and_counted(string header)
    {
        await EnrolledAsync();
        var value = header == "kcprooftoolong" ? Proof(AuthTestHost.Password, NextCode()) + new string('A', OwnProofTexts.MaxHeaderLength) : header;

        var answer = await SendAsync(HttpMethod.Post, Codes, new { }, value);

        ShouldAsk(answer, HttpStatusCode.UnprocessableEntity);
        (await CountAsync("auth_throttle WHERE key LIKE 'stepup:session:%'")).ShouldBe(1);
    }

    [Test]
    public async Task The_longest_allowed_password_fits_the_header()
    {
        var password = string.Concat(Enumerable.Repeat("ä€", 64));

        Proof(password, "123456").Length.ShouldBeLessThanOrEqualTo(OwnProofTexts.MaxHeaderLength);
        await Task.CompletedTask;
    }

    [Test]
    public async Task Five_wrong_proofs_lock_and_the_next_locks_are_longer_in_the_server_mode_only()
    {
        await EnrolledAsync();
        SwitchToServerMode();
        for (var attempt = 0; attempt < AuthThrottleDefaults.StepUpMaxFailures; attempt++)
        {
            await SendAsync(HttpMethod.Post, Codes, new { }, Proof("wrong password here", NextCode()));
        }

        var locked = await SendAsync(HttpMethod.Post, Codes, new { }, Proof(AuthTestHost.Password, NextCode()));
        ShouldAsk(locked, HttpStatusCode.TooManyRequests);
        _time.Advance(TimeSpan.FromMinutes(AuthThrottleDefaults.StepUpLockMinutes + 1));
        await SendAsync(HttpMethod.Post, Codes, new { }, Proof("wrong password here", NextCode()));
        var again = await SendAsync(HttpMethod.Post, Codes, new { }, Proof(AuthTestHost.Password, NextCode()));

        again.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        again.Headers.RetryAfter!.Delta!.Value.ShouldBeGreaterThan(TimeSpan.FromMinutes(AuthThrottleDefaults.StepUpLockMinutes));
    }

    [Test]
    public async Task A_level_is_forgotten_after_seven_days_without_a_failure_and_ended_sessions_lose_their_counters()
    {
        await EnrolledAsync();
        SwitchToServerMode();
        for (var attempt = 0; attempt < AuthThrottleDefaults.StepUpMaxFailures; attempt++)
        {
            await SendAsync(HttpMethod.Post, Codes, new { }, Proof("wrong password here", NextCode()));
        }

        (await CountAsync("auth_throttle WHERE key LIKE 'stepup:session:%' AND lock_level > 0")).ShouldBe(1);
        await SweepAsync();
        (await CountAsync("auth_throttle WHERE key LIKE 'stepup:session:%'")).ShouldBe(1);

        await SqlAsync("UPDATE owner_session SET revoked_utc = now()");
        await SweepAsync();

        (await CountAsync("auth_throttle WHERE key LIKE 'stepup:session:%'")).ShouldBe(0);
        await SqlAsync(
            "INSERT INTO auth_throttle (key, failures, lock_level, window_start_utc, locked_until_utc) "
            + "VALUES ('stepup:linked', 5, 2, timestamptz '2026-12-10', timestamptz '2026-12-11')");
        _time.Advance(TimeSpan.FromDays(AuthThrottleDefaults.StepUpLevelDays));
        await SweepAsync();

        (await CountAsync("auth_throttle WHERE key = 'stepup:linked'")).ShouldBe(0);
    }

    [Test]
    public void An_escalated_level_expires_only_with_a_lifetime()
    {
        var now = Start.UtcDateTime;
        var entry = new AuthThrottleEntry { Key = "k", LockLevel = 3, WindowStartUtc = now.AddDays(-8) };

        AuthThrottleRules.CountFailure(entry, AuthThrottleCounters.EscalatingStepUpPolicy, now).ShouldBeFalse();

        entry.LockLevel.ShouldBe(0);
        var kept = new AuthThrottleEntry { Key = "k", LockLevel = 3, WindowStartUtc = now.AddDays(-8) };
        AuthThrottleRules.CountFailure(kept, AuthThrottleCounters.PasswordPathPolicy, now).ShouldBeTrue();
    }

    [Test]
    public async Task Without_an_authenticator_only_setting_one_up_is_possible_with_the_password_alone()
    {
        var host = await StartAsync();
        _cookie = await host.SetUpOwnerAsync();

        var codes = await SendAsync(HttpMethod.Post, Codes, new { }, Proof(AuthTestHost.Password, null));
        var bare = await SendAsync(HttpMethod.Post, Enrolment, new { });
        var started = await SendAsync(HttpMethod.Post, Enrolment, new { }, Proof(AuthTestHost.Password, null));

        ShouldAsk(codes, HttpStatusCode.Conflict);
        (await codes.Content.ReadAsStringAsync()).ShouldContain(OwnProofTexts.AuthenticatorRequiredTitle);
        ShouldAsk(bare, HttpStatusCode.Forbidden);
        started.StatusCode.ShouldBe(HttpStatusCode.OK, await started.Content.ReadAsStringAsync());
        (await JsonAsync(started)).GetProperty("ownProof").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task With_the_proof_a_password_change_needs_the_current_password_only_once()
    {
        await EnrolledAsync();

        var answer = await SendAsync(HttpMethod.Post, "/api/session/password", new { newPassword = "a new long password" },
            Proof(AuthTestHost.Password, NextCode()));

        answer.StatusCode.ShouldBe(HttpStatusCode.NoContent, await answer.Content.ReadAsStringAsync());
        (await _host!.PostAsync("/api/session/login", new { password = "a new long password" })).StatusCode.ShouldNotBe(HttpStatusCode.UnprocessableEntity);
    }

    [Test]
    public async Task With_the_proof_a_current_password_that_is_sent_along_must_still_be_right()
    {
        await EnrolledAsync();

        var answer = await SendAsync(HttpMethod.Post, "/api/session/password",
            new { currentPassword = "wrong password!", newPassword = "a new long password" }, Proof(AuthTestHost.Password, NextCode()));

        answer.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Test]
    public async Task A_new_password_that_is_too_short_is_refused_before_the_code_is_used_up()
    {
        await EnrolledAsync();
        var code = NextCode();

        var refused = await SendAsync(HttpMethod.Post, "/api/session/password", new { newPassword = "short" }, Proof(AuthTestHost.Password, code));
        var again = await SendAsync(HttpMethod.Post, "/api/session/password", new { newPassword = "a new long password" },
            Proof(AuthTestHost.Password, code));

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        again.StatusCode.ShouldBe(HttpStatusCode.NoContent, await again.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Confirming_the_authenticator_needs_neither_proof_nor_fresh_sign_in_and_one_code_is_asked()
    {
        var host = await StartAsync();
        _cookie = await host.SetUpOwnerAsync();
        var started = await SendAsync(HttpMethod.Post, Enrolment, new { }, Proof(AuthTestHost.Password, null));
        _secret = Secret(await JsonAsync(started));
        _time.Advance(TimeSpan.FromMinutes(9));
        await SqlAsync("UPDATE owner_session SET authenticated_utc = authenticated_utc - interval '1 day'");

        var confirmed = await SendAsync(HttpMethod.Post, Confirm, new { code = Code() });

        confirmed.StatusCode.ShouldBe(HttpStatusCode.OK, await confirmed.Content.ReadAsStringAsync());
        var status = await JsonAsync(await SendAsync(HttpMethod.Get, "/api/session/second-factor", null));
        status.GetProperty("replaceNeedsCurrentCode").GetBoolean().ShouldBeFalse();
        status.GetProperty("ownProof").GetBoolean().ShouldBeTrue();
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        var renewed = await SendAsync(HttpMethod.Post, "/api/session/recovery-codes", new { }, Proof(AuthTestHost.Password, Code()));
        renewed.StatusCode.ShouldBe(HttpStatusCode.OK, await renewed.Content.ReadAsStringAsync());
    }

    [TestCase("POST", Codes)]
    [TestCase("POST", Clients + "/6f9619ff-8b86-d011-b42d-00c04fc964ff/shared-settings")]
    [TestCase("POST", Clients + "/6f9619ff-8b86-d011-b42d-00c04fc964ff/masking")]
    [TestCase("DELETE", Clients + "/6f9619ff-8b86-d011-b42d-00c04fc964ff/masking")]
    [TestCase("PUT", Clients + "/6f9619ff-8b86-d011-b42d-00c04fc964ff/sign-in")]
    [TestCase("POST", Providers)]
    [TestCase("POST", "/api/session/password")]
    [TestCase("POST", Enrolment)]
    [TestCase("POST", "/api/session/recovery-codes")]
    [TestCase("POST", "/" + AppLinkRoutes.Source)]
    [TestCase("POST", "/" + AppLinkRoutes.SourceApply)]
    [TestCase("POST", "/" + AppLinkRoutes.SourceAdopt)]
    [TestCase("POST", "/" + AppLinkRoutes.SourceConfirmHost)]
    [TestCase("POST", PairingCode)]
    [TestCase("POST", McpTokens)]
    [TestCase("POST", McpConnections)]
    [TestCase("PUT", McpPolicy)]
    public async Task The_proof_is_checked_after_every_other_refusal(string method, string path)
    {
        await EnrolledAsync(linked: IsLinkedRoute(path), areas: IsAreaRoute(path));
        var hashed = _host!.Hasher.Verifications;
        var events = await CountAsync("auth_throttle");

        // The session routes are mapped by the host without an app filter.
        if (!path.StartsWith(SessionPrefix, StringComparison.Ordinal))
        {
            var byApp = await SendAsync(new HttpMethod(method), path, BodyFor(path), Proof(AuthTestHost.Password, NextCode()), refuse: true);
            byApp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        await SqlAsync("UPDATE owner_session SET recovery_restricted = true");
        var restricted = await SendAsync(new HttpMethod(method), path, BodyFor(path), Proof(AuthTestHost.Password, NextCode()));

        restricted.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _host.Hasher.Verifications.ShouldBe(hashed);
        (await CountAsync("auth_throttle")).ShouldBe(events);
        restricted.Headers.CacheControl?.ToString().ShouldNotBeNull();
    }

    [TestCase("POST", Codes)]
    [TestCase("POST", Providers)]
    [TestCase("POST", "/" + AppLinkRoutes.Source)]
    [TestCase("POST", PairingCode)]
    [TestCase("POST", McpTokens)]
    [TestCase("POST", McpConnections)]
    [TestCase("PUT", McpPolicy)]
    public async Task The_flood_limit_comes_before_the_proof_and_every_answer_is_not_stored(string method, string path)
    {
        await EnrolledAsync(linked: IsLinkedRoute(path), areas: IsAreaRoute(path));
        // Setting up the authenticator was the first counted request.
        for (var request = 1; request < CogiArt.Common.Api.Auth.Web.KcAuthFloodGate.PermitsPerWindow; request++)
        {
            var asked = await SendAsync(new HttpMethod(method), path, BodyFor(path));
            asked.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            asked.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        }

        var hashed = _host!.Hasher.Verifications;
        var flooded = await SendAsync(new HttpMethod(method), path, BodyFor(path), Proof("wrong password here", NextCode()));

        flooded.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        flooded.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        _host.Hasher.Verifications.ShouldBe(hashed);
        (await CountAsync("auth_throttle WHERE key LIKE 'stepup:%'")).ShouldBe(0);
    }

    [Test]
    public async Task A_provider_is_added_redirected_and_switched_on_with_a_proof()
    {
        await EnrolledAsync();

        var added = await SendAsync(HttpMethod.Post, Providers, Create(false), Proof(AuthTestHost.Password, NextCode()));
        var redirect = new { baseUrl = "https://other.example.com/v1/", apiKey = "key-two", isEnabled = false };
        var asked = await SendAsync(HttpMethod.Put, Provider, redirect);
        (await SendAsync(HttpMethod.Put, Provider, new { baseUrl = Address, isEnabled = false }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var unproven = await SendAsync(HttpMethod.Put, Provider, new { baseUrl = Address, isEnabled = true });
        var switched = await SendAsync(
            HttpMethod.Put, Provider, new { baseUrl = Address, isEnabled = true }, Proof(AuthTestHost.Password, NextCode()));

        added.StatusCode.ShouldBe(HttpStatusCode.NoContent, await added.Content.ReadAsStringAsync());
        ShouldAsk(asked, HttpStatusCode.Forbidden);
        ShouldAsk(unproven, HttpStatusCode.Forbidden);
        switched.StatusCode.ShouldBe(HttpStatusCode.NoContent, await switched.Content.ReadAsStringAsync());
        (await CountAsync("sign_in_event WHERE kind = 10002")).ShouldBe(1); // the switch-off above takes no proof
        (await SendAsync(HttpMethod.Put, Provider, redirect, Proof(AuthTestHost.Password, NextCode())))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Removing_a_provider_takes_a_proof_of_its_own_for_this_provider()
    {
        await EnrolledAsync();
        await AddAsync("cloud");
        await AddAsync("other");

        var without = await SendAsync(HttpMethod.Delete, Provider, null);
        var wrong = await SendAsync(HttpMethod.Delete, Provider, null, Proof("wrong password here", NextCode()));
        var proof = Proof(AuthTestHost.Password, NextCode());
        var right = await SendAsync(HttpMethod.Delete, Provider, null, proof);
        var again = await SendAsync(HttpMethod.Delete, Providers + "/other", null, proof);

        ShouldAsk(without, HttpStatusCode.Forbidden);
        ShouldAsk(wrong, HttpStatusCode.UnprocessableEntity);
        right.StatusCode.ShouldBe(HttpStatusCode.NoContent, await right.Content.ReadAsStringAsync());
        ShouldAsk(again, HttpStatusCode.UnprocessableEntity);
        (await CountAsync("llm_provider_setting WHERE provider_id = 'other'")).ShouldBe(1);
    }

    [Test]
    public async Task Removing_a_model_takes_a_proof_of_its_own()
    {
        await EnrolledAsync();
        await AddAsync("cloud");

        var without = await SendAsync(HttpMethod.Delete, "/api/llm/models/no-such-model", null);
        var right = await SendAsync(HttpMethod.Delete, "/api/llm/models/no-such-model", null, Proof(AuthTestHost.Password, NextCode()));

        ShouldAsk(without, HttpStatusCode.Forbidden);
        right.StatusCode.ShouldBe(HttpStatusCode.NotFound, await right.Content.ReadAsStringAsync());
    }

    [TestCase("""{"clearApiKey":true,"isEnabled":false}""")]
    [TestCase("""{"requiresApiKey":false,"isEnabled":false}""")]
    [TestCase("""{"apiVersion":"2026-01-01","isEnabled":false}""")]
    public async Task A_change_of_key_or_access_of_a_provider_takes_a_proof(string json)
    {
        await EnrolledAsync();
        await AddAsync("cloud");
        var change = JsonSerializer.Deserialize<JsonElement>(json);

        var without = await SendAsync(HttpMethod.Put, Provider, change);
        var wrong = await SendAsync(HttpMethod.Put, Provider, change, Proof("wrong password here", NextCode()));
        var right = await SendAsync(HttpMethod.Put, Provider, change, Proof(AuthTestHost.Password, NextCode()));

        ShouldAsk(without, HttpStatusCode.Forbidden);
        ShouldAsk(wrong, HttpStatusCode.UnprocessableEntity);
        right.StatusCode.ShouldBe(HttpStatusCode.NoContent, await right.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Renaming_and_switching_on_a_switched_off_provider_takes_a_proof()
    {
        await EnrolledAsync();
        await AddAsync("cloud");
        // A provider added with a key is on: switch it off first.
        (await SendAsync(HttpMethod.Put, Provider, new { isEnabled = false })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var change = new { providerName = "Renamed", isEnabled = true };

        var without = await SendAsync(HttpMethod.Put, Provider, change);
        var wrong = await SendAsync(HttpMethod.Put, Provider, change, Proof("wrong password here", NextCode()));
        var right = await SendAsync(HttpMethod.Put, Provider, change, Proof(AuthTestHost.Password, NextCode()));

        ShouldAsk(without, HttpStatusCode.Forbidden);
        ShouldAsk(wrong, HttpStatusCode.UnprocessableEntity);
        right.StatusCode.ShouldBe(HttpStatusCode.NoContent, await right.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Renaming_reordering_and_switching_off_a_provider_take_no_proof()
    {
        await EnrolledAsync();
        await AddAsync("cloud", enabled: true);

        var renamed = await SendAsync(HttpMethod.Put, Provider, new { providerName = "Renamed", priority = 3, isEnabled = true });
        var off = await SendAsync(HttpMethod.Put, Provider, new { isEnabled = false });

        renamed.StatusCode.ShouldBe(HttpStatusCode.NoContent, await renamed.Content.ReadAsStringAsync());
        off.StatusCode.ShouldBe(HttpStatusCode.NoContent, await off.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Adding_a_model_takes_a_proof()
    {
        await EnrolledAsync();
        await AddAsync("cloud", enabled: true);
        var model = new { modelId = "chat", modelName = "chat", apiModelId = "chat", providerId = "cloud" };

        var without = await SendAsync(HttpMethod.Post, "/" + LlmRoutes.Models, model);
        var right = await SendAsync(HttpMethod.Post, "/" + LlmRoutes.Models, model, Proof(AuthTestHost.Password, NextCode()));

        ShouldAsk(without, HttpStatusCode.Forbidden);
        right.StatusCode.ShouldBe(HttpStatusCode.NoContent, await right.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task A_first_default_at_a_cloud_provider_takes_a_proof_and_switching_a_model_off_is_logged()
    {
        await EnrolledAsync();
        await AddAsync("cloud", enabled: true);
        var model = new { modelId = "chat", modelName = "chat", apiModelId = "chat", providerId = "cloud" };
        (await SendAsync(HttpMethod.Post, "/" + LlmRoutes.Models, model, Proof(AuthTestHost.Password, NextCode())))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var chosen = await SendAsync(HttpMethod.Put, "/api/llm/models/chat/default", null);
        var off = await SendAsync(HttpMethod.Put, "/api/llm/models/chat/enabled", new { isEnabled = false });

        ShouldAsk(chosen, HttpStatusCode.Forbidden);
        off.StatusCode.ShouldBe(HttpStatusCode.NoContent, await off.Content.ReadAsStringAsync());
        (await CountAsync("sign_in_event WHERE kind = 10002")).ShouldBe(1);
    }

    [Test]
    public async Task Switching_a_provider_off_and_renaming_it_stand_in_the_sign_in_log()
    {
        await EnrolledAsync();
        await AddAsync("cloud", enabled: true);

        var renamed = await SendAsync(HttpMethod.Put, Provider, new { providerName = "Renamed", baseUrl = Address, isEnabled = true });
        var off = await SendAsync(HttpMethod.Put, Provider, new { baseUrl = Address, isEnabled = false });
        var same = await SendAsync(HttpMethod.Put, Provider, new { baseUrl = Address, isEnabled = false, priority = 2 });

        renamed.StatusCode.ShouldBe(HttpStatusCode.NoContent, await renamed.Content.ReadAsStringAsync());
        off.StatusCode.ShouldBe(HttpStatusCode.NoContent, await off.Content.ReadAsStringAsync());
        same.StatusCode.ShouldBe(HttpStatusCode.NoContent, await same.Content.ReadAsStringAsync());
        (await CountAsync("sign_in_event WHERE kind = 10002")).ShouldBe(2);
    }

    // Two requests: the second is checked while the provider is still on, and stored only after the first switched it off.
    [Test]
    public async Task A_rename_checked_before_the_provider_was_switched_off_does_not_switch_it_on_again()
    {
        await EnrolledAsync();
        const string local = "http://127.0.0.1:1234/v1/";
        var body = new { providerName = "Renamed", baseUrl = local, isEnabled = true };
        (await SendAsync(HttpMethod.Post, Providers,
                new { providerId = "cloud", providerName = "cloud", requiresApiKey = false, baseUrl = local, isEnabled = true, priority = 1 },
                Proof(AuthTestHost.Password, NextCode())))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Put, Provider, body)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var release = new TaskCompletionSource();
        var held = _host!.App.Services.GetRequiredService<LlmChoiceGate>().RunAsync(
            async () =>
            {
                await release.Task;
                return 0;
            },
            CancellationToken.None);
        var late = SendAsync(HttpMethod.Put, Provider, body);
        await Task.Delay(TimeSpan.FromSeconds(3));
        late.IsCompleted.ShouldBeFalse();
        await UseAsync(context => context.Set<LlmProviderSetting>().ExecuteUpdateAsync(set => set.SetProperty(provider => provider.IsEnabled, false)));
        release.SetResult();
        await held;

        var answer = await late;

        answer.StatusCode.ShouldBe(HttpStatusCode.Conflict, await answer.Content.ReadAsStringAsync());
        (await UseAsync(context => context.Set<LlmProviderSetting>().CountAsync(provider => provider.IsEnabled))).ShouldBe(0);
    }

    [Test]
    public async Task The_sign_in_log_takes_a_proof()
    {
        await EnrolledAsync();

        var without = await SendAsync(HttpMethod.Post, "/api/session/events", null);
        var read = await SendAsync(HttpMethod.Get, "/api/session/events", null);
        var right = await SendAsync(HttpMethod.Post, "/api/session/events", null, Proof(AuthTestHost.Password, NextCode()));

        ShouldAsk(without, HttpStatusCode.Forbidden);
        read.StatusCode.ShouldBeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);
        right.StatusCode.ShouldBe(HttpStatusCode.OK, await right.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Without_a_proof_per_action_a_key_and_a_provider_are_removed_as_before()
    {
        _cookie = await (await StartAsync(ownProof: false)).SetUpOwnerAsync();
        var added = await SendAsync(HttpMethod.Post, Providers, Create(false));

        var cleared = await SendAsync(HttpMethod.Put, Provider, new { clearApiKey = true, isEnabled = false });
        var deleted = await SendAsync(HttpMethod.Delete, Provider, null);

        added.StatusCode.ShouldBe(HttpStatusCode.NoContent, await added.Content.ReadAsStringAsync());
        cleared.StatusCode.ShouldBe(HttpStatusCode.NoContent, await cleared.Content.ReadAsStringAsync());
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent, await deleted.Content.ReadAsStringAsync());
    }

    private async Task AddAsync(string providerId, bool enabled = false)
    {
        var body = new
        {
            providerId, providerName = providerId, apiKey = "key-one", requiresApiKey = true, baseUrl = Address, isEnabled = enabled, priority = 1,
        };
        var added = await SendAsync(HttpMethod.Post, Providers, body, Proof(AuthTestHost.Password, NextCode()));
        added.StatusCode.ShouldBe(HttpStatusCode.NoContent, await added.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task A_code_carries_exactly_the_rights_chosen_with_it()
    {
        await EnrolledAsync();

        var created = await SendAsync(
            HttpMethod.Post, Codes, new { sections = new[] { AppLinkProtocol.AiProvidersSection }, signIn = true },
            Proof(AuthTestHost.Password, NextCode()));

        created.StatusCode.ShouldBe(HttpStatusCode.OK, await created.Content.ReadAsStringAsync());
        var body = await JsonAsync(created);
        body.GetProperty("rights").EnumerateArray().Select(right => right.GetString())
            .ShouldBe([AppLinkProtocol.AiProvidersSection, "sign-in"]);
        using var linked = _host!.App.GetTestClient();
        await LinkedAppProbe.ConnectAsync(linked, body.GetProperty("code").GetString()!);
        var list = await JsonAsync(await SendAsync(HttpMethod.Get, Clients, null));
        list.GetProperty("ownProof").GetBoolean().ShouldBeTrue();
        list.GetProperty("clients")[0].GetProperty("signIn").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task The_sign_in_right_cannot_be_asked_for_as_a_section_and_needs_its_routes()
    {
        await EnrolledAsync(mapSignIn: false);

        var smuggled = await SendAsync(
            HttpMethod.Post, Codes, new { sections = new[] { AppLinkProtocol.AiProvidersSection, "sign-in" } },
            Proof(AuthTestHost.Password, NextCode()));
        var without = await SendAsync(HttpMethod.Post, Codes, new { signIn = true }, Proof(AuthTestHost.Password, NextCode()));

        smuggled.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        without.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CountAsync("app_link_client")).ShouldBe(0);
    }

    [Test]
    public async Task With_the_option_off_a_proof_header_and_sign_in_change_nothing()
    {
        var host = await StartAsync(ownProof: false);
        _cookie = await host.SetUpOwnerAsync();

        var fresh = await SendAsync(HttpMethod.Post, Codes, new { signIn = true }, Proof("wrong password here", null));
        var list = await JsonAsync(await SendAsync(HttpMethod.Get, Clients, null));
        list.TryGetProperty("ownProof", out _).ShouldBeFalse();
        list.GetProperty("clients")[0].TryGetProperty("signIn", out _).ShouldBeFalse();
        _time.Advance(TimeSpan.FromHours(1));
        var stale = await SendAsync(HttpMethod.Post, Codes, new { }, Proof(AuthTestHost.Password, null));

        fresh.StatusCode.ShouldBe(HttpStatusCode.OK, await fresh.Content.ReadAsStringAsync());
        var body = await JsonAsync(fresh);
        body.TryGetProperty("rights", out _).ShouldBeFalse();
        stale.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        stale.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.HeaderValue]);
        (await JsonAsync(await SendAsync(HttpMethod.Get, "/api/session/second-factor", null)))
            .TryGetProperty("ownProof", out _).ShouldBeFalse();
    }

    [TestCase("POST", Providers)]
    [TestCase("POST", Codes)]
    public async Task With_the_option_off_there_is_no_new_flood_limit(string method, string path)
    {
        var host = await StartAsync(ownProof: false);
        _cookie = await host.SetUpOwnerAsync();
        _time.Advance(TimeSpan.FromHours(1));

        for (var request = 0; request < 31; request++)
        {
            (await SendAsync(new HttpMethod(method), path, new { })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    [TestCase("/api/session/totp/disable")]
    [TestCase("/api/session/recovery-codes")]
    public async Task The_authenticator_is_not_removed_and_no_codes_are_renewed_without_a_proof(string path)
    {
        await EnrolledAsync();
        var codes = await CountAsync("owner_recovery_code WHERE used_utc IS NULL");

        var answer = await SendAsync(HttpMethod.Post, path, new { });

        ShouldAsk(answer, HttpStatusCode.Forbidden);
        (await CountAsync("owner_account WHERE protected_totp_secret IS NOT NULL")).ShouldBe(1);
        (await CountAsync("owner_recovery_code WHERE used_utc IS NULL")).ShouldBe(codes);
    }

    [Test]
    public async Task In_the_local_mode_the_second_lock_is_as_long_as_the_first()
    {
        await EnrolledAsync();
        for (var attempt = 0; attempt < AuthThrottleDefaults.StepUpMaxFailures; attempt++)
        {
            await SendAsync(HttpMethod.Post, Codes, new { }, Proof("wrong password here", NextCode()));
        }

        _time.Advance(TimeSpan.FromMinutes(AuthThrottleDefaults.StepUpLockMinutes + 1));
        for (var attempt = 0; attempt < AuthThrottleDefaults.StepUpMaxFailures; attempt++)
        {
            await SendAsync(HttpMethod.Post, Codes, new { }, Proof("wrong password here", NextCode()));
        }

        var again = await SendAsync(HttpMethod.Post, Codes, new { }, Proof(AuthTestHost.Password, NextCode()));

        again.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        again.Headers.RetryAfter!.Delta!.Value.ShouldBeLessThanOrEqualTo(TimeSpan.FromMinutes(AuthThrottleDefaults.StepUpLockMinutes));
    }

    [Test]
    public async Task With_the_option_an_apps_own_policy_does_not_start()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(map: app =>
            app.MapCogiArtCommonAppLinkSource(
                KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.Policy("own-policy"), (_, _) => { })));

        failure.Message.ShouldContain(nameof(KcAuthOptions.OwnProofPerAction));
    }

    private static object Create(bool enabled) => new
    {
        providerId = "cloud", providerName = "Cloud", apiKey = "key-one", requiresApiKey = true, baseUrl = Address, isEnabled = enabled,
        priority = 1,
    };

    private async Task<AuthTestHost> StartAsync(
        bool ownProof = true, bool mapSignIn = true, Action<WebApplication>? map = null, bool linked = false, bool areas = false) =>
        _host = areas
            ? await StartAreasAsync()
            : await (linked ? StartAsync<OwnProofLinkedTestDbContext> : (Starter)StartAsync<OwnProofSourceTestDbContext>)(
                ownProof, mapSignIn, map, linked);

    private Task<AuthTestHost> StartAsync<TContext>(
        bool ownProof, bool mapSignIn, Action<WebApplication>? map, bool linked)
        where TContext : DbContext =>
        AuthTestHost.StartAsync<TContext>(
            auth =>
            {
                auth.OwnProofPerAction = ownProof;
            },
            _time,
            logs: _logs,
            common: options =>
            {
                options.Llm.Enabled = true;
                options.Llm.SecretPurpose = TestHost.TestSecretPurpose;
                options.AboutMe.Recipients = [new KcAboutMeRecipient("other-app", "Other") { MaskKinds = [AboutMeKind.Street] }];
                options.AppLink.SourceEnabled = !linked;
                options.AppLink.LinkedEnabled = linked;
                AppLinkSourceHost.Valid(options.AppLink);
                options.AppLink.AppName = LinkedAppProbe.AppName;
            },
            map: app =>
            {
                if (map is not null)
                {
                    map(app);
                    return;
                }

                app.MapCogiArtCommonLlm((endpoint, _) => Guard(endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName)));
                if (linked)
                {
                    app.MapCogiArtCommonAppLinkLinked(
                        KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, (endpoint, _) => Guard(endpoint));
                    return;
                }

                app.MapCogiArtCommonAppLinkSource(
                    KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, (endpoint, _) => Guard(endpoint));
                if (mapSignIn)
                {
                    app.MapCogiArtCommonSignInRight(
                        KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, (endpoint, _) => Guard(endpoint));
                    app.MapCogiArtCommonSignInSource((_, _) => { });
                }
            },
            services: services =>
            {
                services.WithoutModelInstaller().AddCogiArtCommonLibrarySourcePorts();
                if (mapSignIn && !linked)
                {
                    services.AddCogiArtCommonSignInSource<TContext>();
                }
            });

    private Task<AuthTestHost> StartAreasAsync() =>
        AuthTestHost.StartAsync<OwnProofAreasTestDbContext>(
            auth =>
            {
                auth.OwnProofPerAction = true;
                auth.PasskeyOrigin = "http://localhost:5210";
            },
            _time,
            common: options =>
            {
                options.Mcp.Enabled = true;
                KcMcpOptionsTests.Valid(options.Mcp);
                options.McpClient.Enabled = true;
                KcMcpClientOptionsTests.Valid(options.McpClient);
                options.Devices.Enabled = true;
                KcDevicesOptionsTests.Valid(options.Devices);
                options.Devices.Scopes = [KcDevicesOptionsTests.ValidScope];
            },
            map: app =>
            {
                app.MapCogiArtCommonMcp(KcAuthOptions.DefaultSchemeName, (endpoint, _) => Guard(endpoint));
                app.MapCogiArtCommonMcpClient((endpoint, _) => Guard(endpoint));
                app.MapCogiArtCommonDevices((endpoint, _) => Guard(endpoint));
            },
            services: services => services.WithoutModelInstaller());

    [Test]
    public async Task A_request_that_is_asked_twice_is_proven_once()
    {
        const string Twice = "/api/test/twice";
        await StartAsync(map: app => app.MapPost(Twice, () => Results.NoContent())
            .RequireScheme(KcAuthOptions.DefaultSchemeName).RequireFreshOwnerSignIn().RequireFreshOwnerSignIn());
        _cookie = await _host!.SetUpOwnerAsync();
        await EnrolAsync();

        var answer = await SendAsync(HttpMethod.Post, Twice, new { }, Proof(AuthTestHost.Password, NextCode()));

        answer.StatusCode.ShouldBe(HttpStatusCode.NoContent, await answer.Content.ReadAsStringAsync());
        (await CountAsync("sign_in_event WHERE kind = 10001 AND outcome = 1")).ShouldBe(0);
    }

    // Given with password and code, as the sign-in itself.
    private static readonly string[] LastingAccess =
    [
        AppLinkRoutes.Codes, AppLinkRoutes.Source, AppLinkRoutes.ClientMasking, AppLinkRoutes.ClientSharedSettings, SignInRoutes.Right, SignInRoutes.ApproveFresh,
        McpRoutes.Tokens, DevicesRoutes.PairingCode, McpClientRoutes.Connections, McpClientRoutes.Endpoint, McpClientRoutes.Token,
    ];

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    public async Task Every_route_that_demands_a_fresh_sign_in_demands_the_proof(bool linked, bool areas)
    {
        await EnrolledAsync(linked: linked, areas: areas);
        var demanding = _host!.App.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<KcFreshSignInMetadata>() is not null
                && endpoint.Metadata.GetMetadata<KcOwnProofExemptMetadata>() is null)
            .ToList();

        demanding.ShouldNotBeEmpty();
        demanding.Count(endpoint => endpoint.RoutePattern.RawText!.Contains(AuthRoutes.Passkeys, StringComparison.Ordinal)).ShouldBe(areas ? 2 : 0);
        KcWriteKinds.Unclassified(_host.App.Services.GetRequiredService<EndpointDataSource>().Endpoints)
            .Where(route => !route.Contains("api/test", StringComparison.Ordinal)).ShouldBeEmpty();
        var known = ActionRoutes();
        demanding.Select(endpoint => endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods[0] + " " + endpoint.RoutePattern.RawText!.TrimStart('/'))
            .Where(route => !known.Contains(route))
            .ShouldBeEmpty("a route that demands a proof needs an action text in kc-own-proof-routes.constants.ts");
        foreach (var endpoint in demanding)
        {
            var route = endpoint.RoutePattern.RawText!.TrimStart('/');
            (endpoint.Metadata.GetMetadata<KcPasskeyProofMetadata>() is not null).ShouldBe(
                !route.StartsWith(AuthRoutes.State, StringComparison.Ordinal) && !LastingAccess.Contains(route), route);
            var path = "/" + Regex.Replace(endpoint.RoutePattern.RawText!.TrimStart('/'), "\\{[^}]+\\}", "6f9619ff-8b86-d011-b42d-00c04fc964ff");
            var method = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods[0];
            var answer = await SendAsync(new HttpMethod(method), path, BodyFor(path));

            answer.Headers.TryGetValues(KcFreshSignIn.HeaderName, out var values).ShouldBeTrue($"{method} {path} {answer.StatusCode}");
            values!.Single().ShouldBe(OwnProofTexts.HeaderValue, $"{method} {path}");
        }
    }

    [TestCase(AuthTestHost.Password)]
    [TestCase("wrong password here")]
    public async Task Nothing_of_the_proof_reaches_a_log_or_an_answer(string password)
    {
        await EnrolledAsync();
        _logs.Clear();
        var code = NextCode();
        var proof = Proof(password, code);

        var answer = await SendAsync(HttpMethod.Post, Codes, new { }, proof);

        var encoded = proof[(OwnProofTexts.Scheme.Length + 1)..];
        // Read the log before the database is searched: that search writes the secrets into the log itself.
        var logged = _logs.AllText.ToList();
        logged.ShouldNotBeEmpty();
        foreach (var secret in new[] { password, encoded, code })
        {
            (await CountAsync($"sign_in_event row_value WHERE strpos(row_value::text, '{secret}') > 0")).ShouldBe(0);
            (await CountAsync($"auth_throttle row_value WHERE strpos(row_value::text, '{secret}') > 0")).ShouldBe(0);
        }

        var text = string.Join('\n', logged) + await answer.Content.ReadAsStringAsync() + answer.Headers;
        text.ShouldNotContain(password);
        text.ShouldNotContain(encoded);
        text.ShouldNotContain(code);
    }

    [TestCase(true, true, true)]
    [TestCase(true, false, false)]
    [TestCase(false, true, false)]
    public async Task The_step_up_check_lengthens_its_locks_only_for_the_proof_in_the_server_mode(bool server, bool ownProof, bool longer)
    {
        var host = await StartAsync(ownProof: ownProof);
        await host.SetUpOwnerAsync();
        if (server)
        {
            SwitchToServerMode();
        }

        var session = Guid.NewGuid();

        async Task<TimeSpan> LockAsync()
        {
            while (true)
            {
                await using var scope = host.App.Services.CreateAsyncScope();
                var owner = await scope.ServiceProvider.GetRequiredService<IOwnerAccountRepository>().FindAsync(CancellationToken.None);
                var outcome = await scope.ServiceProvider.GetRequiredService<StepUpCodeCheck>().CheckAsync(
                    owner!,
                    new StepUpCodeAttempt(
                        session, new SignInDevice(default, default, null), SignInEventKind.StepUp, null, false, () => false),
                    _time.GetUtcNow().UtcDateTime);
                if (outcome!.Result == SecondFactorResult.Locked)
                {
                    return outcome.RetryAfter!.Value;
                }
            }
        }

        var first = await LockAsync();
        _time.Advance(first + TimeSpan.FromSeconds(1));
        var second = await LockAsync();

        (second > first).ShouldBe(longer, $"{first} then {second}");
    }

    [Test]
    public async Task The_server_log_names_the_route_of_a_proven_and_of_a_refused_action_never_the_address_typed()
    {
        await EnrolledAsync();
        _logs.Clear();

        await SendAsync(HttpMethod.Post, Clients + "/6f9619ff-8b86-d011-b42d-00c04fc964ff/shared-settings", new { }, Proof(AuthTestHost.Password, NextCode()));
        await SendAsync(HttpMethod.Post, Codes, new { }, Proof("wrong password here", NextCode()));

        _logs.Messages.ShouldContain("Own proof accepted: POST api/app-link/clients/{clientId:guid}/shared-settings");
        _logs.Messages.ShouldContain("Own proof refused: POST api/app-link/codes");
    }

    private static IReadOnlySet<string> ActionRoutes() =>
        Regex.Matches(
                File.ReadAllText(Path.Combine(RepositoryPaths.RepositoryRoot(), "CogiArt.Common.Ui", "src", "auth", "own-proof", "kc-own-proof-routes.constants.ts")),
                "'((?:GET|POST|PUT|DELETE) [^']+)'")
            .Select(match => match.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);

    private static object BodyFor(string path) => path == McpPolicy ? new { policy = 1, fingerprint = "f" } : new { };

    private static bool IsAreaRoute(string path) =>
        path == PairingCode || path == McpTokens || path == McpConnections || path == McpPolicy;

    private static RouteHandlerBuilder Guard(RouteHandlerBuilder endpoint)
    {
        endpoint.AddEndpointFilter(async (context, next) =>
            context.HttpContext.Request.Headers.ContainsKey(Refused)
                ? Results.StatusCode(StatusCodes.Status403Forbidden)
                : await next(context));
        return endpoint;
    }

    private static bool IsLinkedRoute(string path) => path.StartsWith("/" + AppLinkRoutes.Source, StringComparison.Ordinal);

    private async Task EnrolledAsync(bool mapSignIn = true, bool linked = false, bool areas = false)
    {
        var host = await StartAsync(mapSignIn: mapSignIn, linked: linked, areas: areas);
        _cookie = await host.SetUpOwnerAsync();
        await EnrolAsync();
    }

    // The server mode asks for a setup code and HTTPS; the brake reads the mode per request, so it is switched on after the setup.
    private void SwitchToServerMode() =>
        _host!.App.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Hosting.Mode = KcHostingMode.Server;

    private async Task EnrolAsync()
    {
        var started = await SendAsync(HttpMethod.Post, Enrolment, new { }, Proof(AuthTestHost.Password, null));
        started.StatusCode.ShouldBe(HttpStatusCode.OK, await started.Content.ReadAsStringAsync());
        _secret = Secret(await JsonAsync(started));
        var confirmed = await SendAsync(HttpMethod.Post, Confirm, new { code = Code() });
        confirmed.StatusCode.ShouldBe(HttpStatusCode.OK, await confirmed.Content.ReadAsStringAsync());
    }

    private static byte[] Secret(JsonElement enrolment)
    {
        Base32.TryDecode(enrolment.GetProperty("secret").GetString()!, out var secret).ShouldBeTrue();
        return secret;
    }

    private string Code() => Totp.Code(_secret, Totp.StepAt(_time.GetUtcNow().UtcDateTime));

    // A code works once, so every proof waits for the next one.
    private string NextCode()
    {
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        return Code();
    }

    private static string Proof(string password, string? code) =>
        OwnProofTexts.Scheme + " " + Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(
            new { password, code }, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body, string? proof = null, bool refuse = false)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("Sec-Fetch-Site", "same-origin");
        request.Headers.Add(HeaderNames.Cookie, _cookie);
        if (proof is not null)
        {
            request.Headers.TryAddWithoutValidation(HeaderNames.Authorization, proof);
        }

        if (refuse)
        {
            request.Headers.Add(Refused, "1");
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return _host!.Client.SendAsync(request);
    }

    private static void ShouldAsk(HttpResponseMessage answer, HttpStatusCode status)
    {
        answer.StatusCode.ShouldBe(status);
        answer.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([OwnProofTexts.HeaderValue]);
        answer.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage answer) =>
        JsonDocument.Parse(await answer.Content.ReadAsStringAsync()).RootElement.Clone();

    private async Task<TResult> UseAsync<TResult>(Func<DbContext, Task<TResult>> use)
    {
        await using var scope = _host!.App.Services.CreateAsyncScope();
        DbContext context = (DbContext?)scope.ServiceProvider.GetService<OwnProofSourceTestDbContext>()
            ?? (DbContext?)scope.ServiceProvider.GetService<OwnProofAreasTestDbContext>()
            ?? scope.ServiceProvider.GetRequiredService<OwnProofLinkedTestDbContext>();
        return await use(context);
    }

    private Task<int> CountAsync(string from) =>
        UseAsync(context => context.Database.SqlQueryRaw<int>($"SELECT count(*)::int AS \"Value\" FROM {from}").SingleAsync());

    private Task<int> SqlAsync(string sql) => UseAsync(context => context.Database.ExecuteSqlRawAsync(sql));

    private Task<DateTime> SignedInAtAsync() => UseAsync(context =>
        context.Database.SqlQueryRaw<DateTime>("SELECT max(authenticated_utc) AS \"Value\" FROM owner_session").SingleAsync());

    private async Task SweepAsync()
    {
        await using var scope = _host!.App.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAuthThrottleRepository>()
            .DeleteStaleAsync(_time.GetUtcNow().UtcDateTime, CancellationToken.None);
    }
}
