// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The session routes over a real host and database: the state, the first setup (local without code, with the setup code when required),
/// the sign-in into a cookie that holds only a session id, the brake (429 before the password hash; a bad body is 400 and neither counts
/// nor hashes; a locked whole way still lets the owner in from a fresh address), the flood limit, sign-out, the password change (fresh
/// sign-in, revokes the other sessions) and the sign-in log. Owner routes accept only the session cookie.
/// </summary>
[TestFixture]
[NonParallelizable]
public class AuthEndpointsTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private AuthTestHost? _host;
    private string? _folder;

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [TearDown]
    public async Task TearDown()
    {
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }

        if (_folder is not null && Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void Mapping_with_the_area_off_is_refused()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddCogiArtCommon<AuthOnlyTestDbContext>(options => options.Speech.Enabled = false);
        using var app = builder.Build();

        Should.Throw<InvalidOperationException>(() => app.MapCogiArtCommonAuth()).Message.ShouldBe(KcAuthOptions.AreaNotEnabledMessage);
    }

    [Test]
    public async Task The_first_setup_in_the_local_mode_signs_the_owner_in_and_a_second_one_is_refused()
    {
        var host = await StartAsync();
        (await State(host)).GetProperty("state").GetString().ShouldBe("SetupRequired");

        var cookie = await host.SetUpOwnerAsync();

        cookie.ShouldStartWith("owner_session=");
        var state = await State(host, cookie);
        state.GetProperty("state").GetString().ShouldBe("SignedIn");
        state.GetProperty("passwordMinLength").GetInt32().ShouldBe(12);
        (await host.PostAsync("/api/session/setup", new { password = AuthTestHost.Password })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await State(host)).GetProperty("state").GetString().ShouldBe("SignedOut");
    }

    [Test]
    public async Task A_short_password_is_refused_at_setup()
    {
        var host = await StartAsync();

        (await host.PostAsync("/api/session/setup", new { password = "too short" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task A_required_setup_code_must_be_named_and_is_retired_after_the_setup()
    {
        _folder = Path.Combine(Path.GetTempPath(), "kc-auth-" + Guid.NewGuid().ToString("N"));
        var file = Path.Combine(_folder, "setup-code.txt");
        var host = await StartAsync(options =>
        {
            options.RequireSetupCode = true;
            options.SetupCodeFile = file;
        });
        (await State(host)).GetProperty("setupCodeRequired").GetBoolean().ShouldBeTrue();
        var code = File.ReadAllText(file).Trim();

        (await host.PostAsync("/api/session/setup/code", new { setupCode = "AAAA-AAAA-AAAA-AAAA" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await host.PostAsync("/api/session/setup", new { password = AuthTestHost.Password })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await host.PostAsync("/api/session/setup/code", new { setupCode = code })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await host.PostAsync("/api/session/setup", new { password = AuthTestHost.Password, setupCode = code })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        File.Exists(file).ShouldBeFalse();
    }

    [Test]
    public async Task A_sign_in_sets_a_cookie_with_a_session_id_only_and_a_wrong_password_is_401()
    {
        var host = await StartAsync();
        await host.SetUpOwnerAsync();

        var response = await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var setCookie = response.Headers.GetValues(HeaderNames.SetCookie).Single(value => value.StartsWith("owner_session="));
        setCookie.ToLowerInvariant().ShouldContain("httponly");
        setCookie.ToLowerInvariant().ShouldContain("samesite=strict");
        setCookie.ShouldNotContain(AuthTestHost.Password);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();

        (await host.PostAsync("/api/session/login", new { password = "wrong password!" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task The_sixth_wrong_password_from_one_address_is_refused_before_the_hash()
    {
        var host = await StartAsync();
        await host.SetUpOwnerAsync();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            (await host.PostAsync("/api/session/login", new { password = "wrong password!" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var checks = host.Hasher.Verifications;
        var refused = await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password });

        refused.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        refused.Headers.RetryAfter.ShouldNotBeNull().Delta.ShouldNotBeNull().TotalSeconds.ShouldBeGreaterThan(0);
        host.Hasher.Verifications.ShouldBe(checks);
        (await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password }, address: "198.51.100.1")).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task An_owner_with_an_authenticator_never_gets_a_session_from_the_password_alone()
    {
        var host = await StartAsync();
        await host.SetUpOwnerAsync();
        await using (var context = TestDatabase.CreateAuthContext())
        {
            await context.Set<CogiArt.Common.Api.Auth.Accounts.OwnerAccount>().ExecuteUpdateAsync(setters => setters
                .SetProperty(owner => owner.ProtectedTotpSecret, "protected")
                .SetProperty(owner => owner.TotpEnrolledUtc, DateTime.UtcNow));
        }

        var withoutCode = await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password });
        var withCode = await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password, code = "123456" });
        var withRecovery = await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password, recoveryCode = "ABCDE-FGHJK" });

        withoutCode.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        withCode.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        withRecovery.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        foreach (var response in new[] { withoutCode, withCode, withRecovery })
        {
            response.Headers.TryGetValues(HeaderNames.SetCookie, out var cookies);
            (cookies ?? []).ShouldNotContain(value => value.StartsWith("owner_session=") && !value.StartsWith("owner_session=;"));
        }

        await using var after = TestDatabase.CreateAuthContext();
        (await after.Set<CogiArt.Common.Api.Auth.Sessions.OwnerSession>().CountAsync(session => session.RevokedUtc == null)).ShouldBe(1);
    }

    [Test]
    public async Task A_bad_body_is_400_and_neither_counts_nor_hashes()
    {
        var host = await StartAsync();
        await host.SetUpOwnerAsync();
        var checks = host.Hasher.Verifications;

        (await host.PostAsync("/api/session/login", new { password = "" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await host.PostAsync("/api/session/login", new { password = new string('x', 129) })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await host.PostAsync("/api/session/login", new { })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        host.Hasher.Verifications.ShouldBe(checks);
        await using var context = TestDatabase.CreateAuthContext();
        (await context.Set<AuthThrottleEntry>().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_locked_whole_way_still_lets_the_owner_in_from_a_fresh_address()
    {
        var host = await StartAsync();
        await host.SetUpOwnerAsync();
        await using (var context = TestDatabase.CreateAuthContext())
        {
            context.Add(new AuthThrottleEntry { Key = "pw:global", WindowStartUtc = DateTime.UtcNow, LockedUntilUtc = DateTime.UtcNow.AddHours(1), LockLevel = 2 });
            await context.SaveChangesAsync();
        }

        (await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password }, address: "198.51.100.77")).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);
        await using var after = TestDatabase.CreateAuthContext();
        (await after.Set<AuthThrottleEntry>().AnyAsync(entry => entry.Key == "pw:global")).ShouldBeFalse();
    }

    [Test]
    public async Task A_flood_from_one_address_is_refused_after_thirty_requests_a_minute()
    {
        var host = await StartAsync();
        for (var request = 0; request < 30; request++)
        {
            (await host.PostAsync("/api/session/login", new { password = "" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        var flooded = await host.PostAsync("/api/session/login", new { password = "" });
        flooded.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        flooded.Headers.RetryAfter.ShouldNotBeNull();
        (await host.PostAsync("/api/session/login", new { password = "" }, address: "198.51.100.1")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Owner_routes_need_the_session_cookie_and_sign_out_ends_it()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        (await host.GetAsync("/api/session/events/reset")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var bearer = new HttpRequestMessage(HttpMethod.Get, "/api/session/events/reset");
        bearer.Headers.Add(HeaderNames.Authorization, "Bearer " + cookie.Split('=')[1]);
        (await host.Client.SendAsync(bearer)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await host.GetAsync("/api/session/events/reset", cookie)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await host.PostAsync("/api/session/logout", cookie: cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await host.GetAsync("/api/session/events/reset", cookie)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await host.PostAsync("/api/session/logout")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_password_change_needs_the_current_password_and_ends_the_other_sessions()
    {
        var host = await StartAsync();
        var first = await host.SetUpOwnerAsync();
        var second = await host.SignInAsync();

        (await host.PostAsync("/api/session/password", new { currentPassword = "wrong password!", newPassword = "a new long password" }, first))
            .StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await host.PostAsync("/api/session/password", new { currentPassword = AuthTestHost.Password, newPassword = "a new long password" }, first))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await host.GetAsync("/api/session/events/reset", second)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await host.GetAsync("/api/session/events/reset", first)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await host.PostAsync("/api/session/login", new { password = "a new long password" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Without_the_proof_a_password_change_without_the_current_password_is_refused()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();

        (await host.PostAsync("/api/session/password", new { newPassword = "a new long password" }, cookie))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task A_password_change_after_fifteen_minutes_asks_for_a_fresh_sign_in()
    {
        var time = new ManualTimeProvider(Start);
        var host = await StartAsync(time: time);
        var cookie = await host.SetUpOwnerAsync();
        time.Advance(TimeSpan.FromMinutes(16));

        var stale = await host.PostAsync("/api/session/password", new { currentPassword = AuthTestHost.Password, newPassword = "a new long password" }, cookie);

        stale.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        stale.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.HeaderValue]);
    }

    [Test]
    public async Task The_sign_in_log_lists_the_newest_first_without_session_ids()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        await host.PostAsync("/api/session/login", new { password = "wrong password!" });

        using (var scope = host.App.Services.CreateScope())
        {
            var log = scope.ServiceProvider.GetRequiredService<ISignInEventRepository>();
            for (var entry = 0; entry < SignInEventDefaults.MaxShown; entry++)
            {
                await log.AddAsync(new SignInEvent
                {
                    Id = Guid.NewGuid(), OccurredUtc = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                    Kind = SignInEventKind.SignOut, Outcome = SignInEventOutcome.Succeeded,
                });
            }
        }

        var response = await host.PostAsync("/api/session/events", new { }, cookie);
        var text = await response.Content.ReadAsStringAsync();
        var page = JsonDocument.Parse(text).RootElement;

        page.GetProperty("totalCount").GetInt32().ShouldBe(SignInEventDefaults.MaxShown + 2);
        var items = page.GetProperty("items").EnumerateArray().ToList();
        items[0].GetProperty("kind").GetInt32().ShouldBe((int)SignInEventKind.SignIn);
        items[0].GetProperty("outcome").GetInt32().ShouldBe((int)SignInEventOutcome.Failed);
        items[0].GetProperty("currentSession").GetBoolean().ShouldBeFalse();
        items[1].GetProperty("kind").GetInt32().ShouldBe((int)SignInEventKind.Setup);
        items[1].GetProperty("currentSession").GetBoolean().ShouldBeTrue();
        items.Count.ShouldBe(SignInEventDefaults.MaxShown);
        text.ShouldNotContain("sessionId");
        (await host.GetAsync("/api/session/events", cookie)).StatusCode.ShouldBeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);
    }

    [Test]
    public async Task Whether_the_log_still_holds_a_reset_of_the_sign_in_is_told_without_the_log()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        const string Path = "/api/session/events/reset";
        var before = await (await host.GetAsync(Path, cookie)).Content.ReadAsStringAsync();
        using (var scope = host.App.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ISignInEventRepository>().AddAsync(new SignInEvent
            {
                Id = Guid.NewGuid(), OccurredUtc = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Kind = SignInEventKind.SignInReset, Outcome = SignInEventOutcome.Succeeded,
            });
        }

        var after = await (await host.GetAsync(Path, cookie)).Content.ReadAsStringAsync();

        before.ShouldBe("""{"reset":false}""");
        after.ShouldBe("""{"reset":true}""");
        (await host.GetAsync(Path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task The_events_that_matter_are_listed_apart_however_many_rows_are_newer()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        SignInEventKind[] listed =
        [
            SignInEventKind.PasswordChange, SignInEventKind.TotpEnabled, SignInEventKind.TotpDisabled,
            SignInEventKind.RecoveryCodesRenewed, SignInEventKind.PasskeyAdded, SignInEventKind.PasskeyRemoved,
            SignInEventKind.SignInReset, SignInEventKind.AppConnected, SignInEventKind.EmergencyLinkCreated,
            SignInEventKind.EmergencyLinkUsed, SignInEventKind.SignInTakenOver, SignInEventKind.AiAddressChanged,
            SignInEventKind.CloudConsentGiven, (SignInEventKind)10_101, (SignInEventKind)10_103,
            (SignInEventKind)10_106, (SignInEventKind)10_110, (SignInEventKind)10_114, (SignInEventKind)10_115,
            (SignInEventKind)11_030,
        ];
        var old = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        using (var scope = host.App.Services.CreateScope())
        {
            var log = scope.ServiceProvider.GetRequiredService<ISignInEventRepository>();
            foreach (var kind in listed)
            {
                await AddAsync(log, kind, old);
            }

            await AddAsync(log, SignInEventKind.SignIn, old, method: OwnerAuthMethod.Passkey);
            await AddAsync(log, SignInEventKind.SignIn, old);
            await AddAsync(log, SignInEventKind.SignIn, old, method: OwnerAuthMethod.Linked);
            await AddAsync(log, SignInEventKind.PasswordChange, old, SignInEventOutcome.Failed);
            foreach (var kind in new[] { SignInEventKind.SignOut, SignInEventKind.StepUp, SignInEventKind.LocksLifted, SignInEventKind.SignOutEverywhere, (SignInEventKind)10_104, (SignInEventKind)10_105 })
            {
                await AddAsync(log, kind, old);
            }

            for (var entry = 0; entry < SignInEventDefaults.MaxShown; entry++)
            {
                await AddAsync(log, SignInEventKind.SignOut, old.AddDays(1));
            }
        }

        var page = await Events(host, cookie);

        var important = page.GetProperty("important").EnumerateArray().ToList();
        important[0].GetProperty("kind").GetInt32().ShouldBe((int)SignInEventKind.Setup);
        important[0].GetProperty("currentSession").GetBoolean().ShouldBeTrue();
        important.Skip(1).Select(item => item.GetProperty("kind").GetInt32()).ShouldBe(
            listed.Select(kind => (int)kind).Append(0).Append(0), ignoreOrder: true);
        important.ShouldAllBe(item => item.GetProperty("outcome").GetInt32() == (int)SignInEventOutcome.Succeeded);
        page.GetProperty("items").GetArrayLength().ShouldBe(SignInEventDefaults.MaxShown);
    }

    [Test]
    public async Task The_events_that_matter_are_the_newest_fifty()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        using (var scope = host.App.Services.CreateScope())
        {
            var log = scope.ServiceProvider.GetRequiredService<ISignInEventRepository>();
            for (var day = 0; day < 60; day++)
            {
                await AddAsync(log, SignInEventKind.PasskeyAdded, new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(day));
            }
        }

        var important = (await Events(host, cookie)).GetProperty("important").EnumerateArray().ToList();

        important.Count.ShouldBe(50);
        important[^1].GetProperty("occurredUtc").GetDateTime().ShouldBe(new DateTime(2000, 1, 12, 0, 0, 0, DateTimeKind.Utc));
    }

    [TestCase(SignInEventOutcome.Failed, 40, true)]
    [TestCase(SignInEventOutcome.Succeeded, 19, true)]
    [TestCase(SignInEventOutcome.Succeeded, 20, false)]
    public async Task A_reset_of_the_sign_in_is_told_until_twenty_successful_steps_followed_it(
        SignInEventOutcome outcome, int newer, bool told)
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        using (var scope = host.App.Services.CreateScope())
        {
            var log = scope.ServiceProvider.GetRequiredService<ISignInEventRepository>();
            var reset = new DateTime(2100, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            await AddAsync(log, SignInEventKind.SignInReset, reset);
            for (var entry = 1; entry <= newer; entry++)
            {
                await AddAsync(log, SignInEventKind.SignIn, reset.AddMinutes(entry), outcome);
            }
        }

        var answer = await (await host.GetAsync("/api/session/events/reset", cookie)).Content.ReadAsStringAsync();

        answer.ShouldBe(told ? """{"reset":true}""" : """{"reset":false}""");
    }

    [Test]
    public void The_cookie_gets_the_host_prefix_in_the_server_mode()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddDataProtection();
        services.AddCogiArtCommon<AuthOnlyTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Hosting.Mode = KcHostingMode.Server;
            options.Auth.Enabled = true;
            options.Auth.SetupCodeFile = Path.Combine(Path.GetTempPath(), "kc-auth-unused", "setup-code.txt");
            KcAuthOptionsTests.Valid(options.Auth);
        });
        using var provider = services.BuildServiceProvider();

        var cookie = provider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(KcAuthOptions.DefaultSchemeName).Cookie;
        cookie.Name.ShouldBe("__Host-owner_session");
        cookie.SecurePolicy.ShouldBe(Microsoft.AspNetCore.Http.CookieSecurePolicy.Always);
    }

    private async Task<AuthTestHost> StartAsync(Action<KcAuthOptions>? configure = null, TimeProvider? time = null) =>
        _host = await AuthTestHost.StartAsync(configure, time);

    private static Task AddAsync(
        ISignInEventRepository log, SignInEventKind kind, DateTime occurredUtc,
        SignInEventOutcome outcome = SignInEventOutcome.Succeeded, OwnerAuthMethod? method = null) =>
        log.AddAsync(new SignInEvent
        {
            Id = Guid.NewGuid(), OccurredUtc = occurredUtc, Kind = kind, Outcome = outcome, Method = method,
        });

    private static async Task<JsonElement> Events(AuthTestHost host, string cookie)
    {
        var response = await host.PostAsync("/api/session/events", new { }, cookie);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    private static async Task<JsonElement> State(AuthTestHost host, string? cookie = null)
    {
        var response = await host.GetAsync("/api/session", cookie);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }
}