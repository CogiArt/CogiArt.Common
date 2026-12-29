// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.Preferences;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The recovery restriction over a real host with the session, preferences, speech, LLM and MCP areas: a sign-in with a recovery code opens a
/// restricted session, a sign-in with password and code or password alone does not; such a session is refused (403 with the restricted
/// mark, never the fresh-sign-in mark) setting up, replacing or removing the authenticator (that the flag survives a set-up is proven at
/// the repository level), the password change, new recovery codes, an MCP token, a provider with its key and every deletion, and may read, step up,
/// and choose a display preference.
/// </summary>
[TestFixture]
[NonParallelizable]
public class RecoveryRestrictionTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 15, TimeSpan.Zero);
    private AuthTestHost? _host;
    private ManualTimeProvider _time = null!;

    [SetUp]
    public Task SetUp()
    {
        _time = new ManualTimeProvider(Start);
        return TestDatabase.ResetAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }
    }

    [Test]
    public async Task Only_a_recovery_code_sign_in_opens_a_restricted_session()
    {
        var host = await StartAsync();
        var setUp = await host.SetUpOwnerAsync();
        await host.SignInAsync();
        var (secret, codes) = await EnrolAsync(host, setUp);
        _time.Advance(TimeSpan.FromSeconds(30));

        (await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password, code = CodeNow(secret) })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);
        (await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password, recoveryCode = codes[0] })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);

        await using var context = TestDatabase.CreateAuthContext();
        var sessions = await context.Set<OwnerSession>().AsNoTracking().ToListAsync();
        sessions.Where(session => session.RecoveryRestricted).ShouldHaveSingleItem().AuthMethod.ShouldBe(OwnerAuthMethod.PasswordRecoveryCode);
        sessions.Where(session => session.AuthMethod != OwnerAuthMethod.PasswordRecoveryCode).ShouldAllBe(session => !session.RecoveryRestricted);
    }

    [Test]
    public async Task The_session_answer_names_a_restricted_session_and_says_nothing_otherwise()
    {
        var host = await StartAsync();
        var (restricted, _) = await RestrictedSessionAsync(host);

        var answer = await Json(await host.GetAsync("/api/session", restricted));
        var anonymous = await Json(await host.GetAsync("/api/session"));

        answer.GetProperty("recoveryRestricted").GetBoolean().ShouldBeTrue();
        anonymous.TryGetProperty("recoveryRestricted", out _).ShouldBeFalse();
    }

    [Test]
    public async Task A_restricted_session_cannot_start_or_confirm_an_authenticator_set_up()
    {
        var host = await StartAsync();
        var (restricted, _) = await RestrictedSessionAsync(host);

        ShouldBeRestricted(await host.PostAsync("/api/session/totp/enrolment", new { }, restricted));
        ShouldBeRestricted(await host.PostAsync("/api/session/totp", new { code = "000000" }, restricted));

        await using var context = TestDatabase.CreateAuthContext();
        var row = await context.Set<OwnerSession>().AsNoTracking().SingleAsync(session => session.RecoveryRestricted);
        row.AuthMethod.ShouldBe(OwnerAuthMethod.PasswordRecoveryCode);
        row.RevokedUtc.ShouldBeNull();
    }

    [Test]
    public async Task A_restricted_session_is_refused_every_protected_change()
    {
        var host = await StartAsync();
        var (restricted, secret) = await RestrictedSessionAsync(host);

        ShouldBeRestricted(await host.PostAsync(
            "/api/session/password", new { currentPassword = AuthTestHost.Password, newPassword = "another long password" }, restricted));
        ShouldBeRestricted(await host.PostAsync("/api/session/totp/disable", new { code = CodeNow(secret) }, restricted));
        ShouldBeRestricted(await host.PostAsync("/api/session/recovery-codes", new { }, restricted));
        ShouldBeRestricted(await host.PostAsync("/" + McpRoutes.Tokens, new { label = "tool" }, restricted));
        ShouldBeRestricted(await host.SendAsync(HttpMethod.Delete, "/" + McpRoutes.Tokens + "/" + Guid.NewGuid(), cookie: restricted));
        ShouldBeRestricted(await host.PostAsync(
            "/" + LlmRoutes.Providers, new { providerId = "own", providerName = "Own", baseUrl = "http://127.0.0.1:9/v1/", apiKey = "secret-key" }, restricted));
        ShouldBeRestricted(await host.SendAsync(HttpMethod.Delete, "/" + LlmRoutes.Providers + "/own", cookie: restricted));
        ShouldBeRestricted(await host.SendAsync(HttpMethod.Delete, "/" + LlmRoutes.Models + "/some-model", cookie: restricted));
        ShouldBeRestricted(await host.SendAsync(HttpMethod.Delete, "/" + SpeechRoutes.Glossary + "/" + Guid.NewGuid(), cookie: restricted));

        await using var context = TestDatabase.CreateAuthContext();
        (await context.Set<CogiArt.Common.Api.Mcp.Tokens.McpAccessToken>().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_stale_restricted_session_gets_only_the_restricted_mark()
    {
        var host = await StartAsync();
        var (restricted, _) = await RestrictedSessionAsync(host);
        _time.Advance(TimeSpan.FromMinutes(16));

        var answer = await host.PostAsync("/" + McpRoutes.Tokens, new { label = "tool" }, restricted);

        ShouldBeRestricted(answer);
        answer.Headers.Contains(KcFreshSignIn.HeaderName).ShouldBeFalse();
    }

    [Test]
    public async Task A_restricted_session_may_read_step_up_and_choose_a_display_preference()
    {
        var host = await StartAsync();
        var (restricted, _) = await RestrictedSessionAsync(host);

        (await host.GetAsync("/api/session/events/reset", restricted)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await host.GetAsync("/api/session/second-factor", restricted)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await host.GetAsync("/" + PreferenceRoutes.Preferences, restricted)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await host.SendAsync(HttpMethod.Put, "/" + PreferenceRoutes.Theme, new { theme = "dark" }, restricted)).IsSuccessStatusCode.ShouldBeTrue();
        (await host.GetAsync("/" + McpRoutes.Tokens, restricted)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await host.GetAsync("/" + LlmRoutes.Providers, restricted)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await host.PostAsync("/api/session/step-up", new { password = "wrong password!", code = "000000" }, restricted)).StatusCode
            .ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Test]
    public async Task An_unrestricted_session_keeps_every_route()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();

        (await host.PostAsync("/" + McpRoutes.Tokens, new { label = "tool" }, cookie)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await host.PostAsync("/api/session/recovery-codes", new { }, cookie)).StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
    }

    private static void ShouldBeRestricted(HttpResponseMessage answer)
    {
        answer.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        answer.Headers.GetValues(KcRecoveryRestriction.HeaderName).ShouldBe([KcRecoveryRestriction.HeaderValue]);
    }

    private async Task<(string Cookie, string Secret)> RestrictedSessionAsync(AuthTestHost host)
    {
        var setUp = await host.SetUpOwnerAsync();
        var (secret, codes) = await EnrolAsync(host, setUp);
        var signedIn = await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password, recoveryCode = codes[0] });
        signedIn.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return (AuthTestHost.SessionCookie(signedIn), secret);
    }

    private async Task<AuthTestHost> StartAsync() =>
        _host = await AuthTestHost.StartAsync<AuthTestDbContext>(
            auth => auth.TotpIssuer = "Test App",
            _time,
            common: options =>
            {
                options.Speech.Enabled = true;
                options.Speech.LocalSttUrl = TestHost.TestSpeechServiceUrl;
                options.Llm.Enabled = true;
                options.Llm.SecretPurpose = TestHost.TestSecretPurpose;
                options.Mcp.Enabled = true;
                KcMcpOptionsTests.Valid(options.Mcp);
            },
            map: app =>
            {
                app.MapCogiArtCommonPreferences((endpoint, _) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName));
                app.MapCogiArtCommonSpeech((endpoint, _) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName));
                app.MapCogiArtCommonLlm((endpoint, _) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName));
                app.MapCogiArtCommonMcp(KcAuthOptions.DefaultSchemeName);
            },
            services: services => services.WithoutModelInstaller());

    private async Task<(string Secret, List<string> Codes)> EnrolAsync(AuthTestHost host, string cookie)
    {
        var enrolmentAnswer = await host.PostAsync("/api/session/totp/enrolment", new { }, cookie);
        enrolmentAnswer.StatusCode.ShouldBe(HttpStatusCode.OK);
        var secret = (await Json(enrolmentAnswer)).GetProperty("secret").GetString()!;
        var confirmed = await host.PostAsync("/api/session/totp", new { code = CodeNow(secret) }, cookie);
        confirmed.StatusCode.ShouldBe(HttpStatusCode.OK);
        var codes = (await Json(confirmed)).GetProperty("recoveryCodes").EnumerateArray().Select(code => code.GetString()!).ToList();
        return (secret, codes);
    }

    private string CodeNow(string secret)
    {
        Base32.TryDecode(secret, out var bytes).ShouldBeTrue();
        return Totp.Code(bytes, Totp.StepAt(_time.GetUtcNow().UtcDateTime));
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
}
