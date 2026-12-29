// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The second factor over a real host: enrolment (secret shown once, stored encrypted), sign-in with password and code (a code once only,
/// also within its window), sign-in with a recovery code (once only, never with a wrong password), step-up (renews the freshness, a wrong
/// one is 422), new recovery codes and removal (with a current code), the authenticator step of the server-mode setup and the start
/// refusal of a server-mode owner without an authenticator.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SecondFactorEndpointsTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 15, TimeSpan.Zero);
    private AuthTestHost? _host;
    private ManualTimeProvider _time = null!;
    private string? _folder;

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

        if (_folder is not null && Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public async Task Enrolment_shows_the_secret_once_stores_it_encrypted_and_ends_the_other_sessions()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        var other = await host.SignInAsync();

        var (secret, codes) = await EnrolAsync(host, cookie);

        codes.Count.ShouldBe(10);
        await using var context = TestDatabase.CreateAuthContext();
        var owner = await context.Set<OwnerAccount>().SingleAsync();
        owner.ProtectedTotpSecret.ShouldNotBeNull().ShouldNotContain(secret);
        owner.TotpEnrolledUtc.ShouldNotBeNull();
        (await context.Set<OwnerRecoveryCode>().CountAsync()).ShouldBe(10);
        (await context.Set<OwnerRecoveryCode>().AnyAsync(code => codes.Contains(code.CodeHash))).ShouldBeFalse();
        (await host.GetAsync("/api/session/events/reset", other)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await host.GetAsync("/api/session/events/reset", cookie)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var status = await Json(await host.GetAsync("/api/session/second-factor", cookie));
        status.GetProperty("totpEnabled").GetBoolean().ShouldBeTrue();
        status.GetProperty("recoveryCodesLeft").GetInt32().ShouldBe(10);
    }

    [Test]
    public async Task A_wrong_confirming_code_enables_nothing()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        (await host.PostAsync("/api/session/totp/enrolment", new { }, cookie)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await host.PostAsync("/api/session/totp", new { code = "000000" }, cookie)).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        await using var context = TestDatabase.CreateAuthContext();
        (await context.Set<OwnerAccount>().SingleAsync()).TotpEnrolledUtc.ShouldBeNull();
    }

    [Test]
    public async Task A_code_signs_in_once_and_never_again()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        var (secret, _) = await EnrolAsync(host, cookie);
        _time.Advance(TimeSpan.FromSeconds(30));
        var code = CodeNow(secret);

        (await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await host.PostAsync("/api/session/login", new { password = "wrong password!", code })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var signedIn = await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password, code });
        var replay = await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password, code });

        signedIn.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        replay.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await using var context = TestDatabase.CreateAuthContext();
        (await context.Set<OwnerSession>().CountAsync(session => session.AuthMethod == OwnerAuthMethod.PasswordTotp)).ShouldBe(2);
    }

    [Test]
    public async Task A_recovery_code_signs_in_once_and_never_with_a_wrong_password()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        var (_, codes) = await EnrolAsync(host, cookie);

        (await host.PostAsync("/api/session/login", new { password = "wrong password!", recoveryCode = codes[0] })).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);
        (await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password, recoveryCode = codes[0].ToLowerInvariant() })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);
        (await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password, recoveryCode = codes[0] })).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);

        await using var context = TestDatabase.CreateAuthContext();
        (await context.Set<OwnerRecoveryCode>().CountAsync(code => code.UsedUtc != null)).ShouldBe(1);
        (await context.Set<OwnerSession>().CountAsync(session => session.AuthMethod == OwnerAuthMethod.PasswordRecoveryCode)).ShouldBe(1);
    }

    [Test]
    public async Task A_step_up_renews_the_freshness_and_a_wrong_one_is_422()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        var (secret, _) = await EnrolAsync(host, cookie);
        _time.Advance(TimeSpan.FromMinutes(16));
        (await host.PostAsync("/api/session/recovery-codes", new { currentCode = CodeNow(secret) }, cookie)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        (await host.PostAsync("/api/session/step-up", new { password = AuthTestHost.Password }, cookie)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await host.PostAsync("/api/session/step-up", new { password = "wrong password!", code = CodeNow(secret) }, cookie)).StatusCode
            .ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await host.PostAsync("/api/session/step-up", new { password = AuthTestHost.Password, code = CodeNow(secret) }, cookie)).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);

        _time.Advance(TimeSpan.FromSeconds(30));
        var renewed = await host.PostAsync("/api/session/recovery-codes", new { currentCode = CodeNow(secret) }, cookie);
        renewed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Json(renewed)).GetProperty("recoveryCodes").GetArrayLength().ShouldBe(10);
    }

    [Test]
    public async Task New_recovery_codes_replace_the_old_ones()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        var (secret, old) = await EnrolAsync(host, cookie);
        _time.Advance(TimeSpan.FromSeconds(30));

        (await host.PostAsync("/api/session/recovery-codes", new { }, cookie)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await host.PostAsync("/api/session/recovery-codes", new { currentCode = CodeNow(secret) }, cookie)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password, recoveryCode = old[0] })).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Removing_the_authenticator_needs_a_code_and_brings_back_the_password_sign_in()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        var (secret, _) = await EnrolAsync(host, cookie);
        _time.Advance(TimeSpan.FromSeconds(30));

        (await host.PostAsync("/api/session/totp/disable", new { code = "000000" }, cookie)).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await host.PostAsync("/api/session/totp/disable", new { code = CodeNow(secret) }, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await using var context = TestDatabase.CreateAuthContext();
        (await context.Set<OwnerRecoveryCode>().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Replacing_the_authenticator_needs_a_current_code()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        var (secret, _) = await EnrolAsync(host, cookie);
        _time.Advance(TimeSpan.FromSeconds(30));

        (await host.PostAsync("/api/session/totp/enrolment", new { }, cookie)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await host.PostAsync("/api/session/totp/enrolment", new { currentCode = CodeNow(secret) }, cookie)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task The_server_mode_setup_needs_a_confirmed_authenticator()
    {
        var host = await StartServerAsync();
        var code = File.ReadAllText(Path.Combine(_folder!, "setup-code.txt")).Trim();

        (await host.PostAsync("/api/session/setup", new { password = AuthTestHost.Password, setupCode = code })).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);
        (await host.PostAsync("/api/session/setup/authenticator", new { setupCode = "AAAA-AAAA-AAAA-AAAA" })).StatusCode
            .ShouldBe(HttpStatusCode.Forbidden);
        var enrolment = await Json(await host.PostAsync("/api/session/setup/authenticator", new { setupCode = code }));
        var secret = enrolment.GetProperty("secret").GetString()!;
        enrolment.GetProperty("otpAuthUri").GetString()!.ShouldStartWith("otpauth://totp/Test%20App:owner?secret=");

        var setup = await host.PostAsync("/api/session/setup", new
        {
            password = AuthTestHost.Password,
            setupCode = code,
            enrolmentId = enrolment.GetProperty("enrolmentId").GetString(),
            code = CodeNow(secret),
        });

        setup.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Json(setup)).GetProperty("recoveryCodes").GetArrayLength().ShouldBe(10);
        AuthTestHost.SessionCookie(setup).ShouldStartWith("__Host-owner_session=");
        (await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task A_spray_on_the_recovery_way_leaves_the_owner_a_strike_like_the_password_way()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        var (_, codes) = await EnrolAsync(host, cookie);

        for (var attempt = 0; attempt < AuthThrottleDefaults.PasswordPathMaxFailures; attempt++)
        {
            (await host.PostAsync(
                "/api/session/login", new { password = "wrong password!", recoveryCode = "ZZZZZ-ZZZZZ" }, address: $"198.51.100.{attempt + 20}"))
                .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        (await host.PostAsync("/api/session/login", new { password = "wrong password!", recoveryCode = "ZZZZZ-ZZZZZ" }, address: "198.51.100.20"))
            .StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password, recoveryCode = codes[0] }, address: "192.0.2.77"))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_wrong_and_a_right_password_do_the_same_checks()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        var (secret, _) = await EnrolAsync(host, cookie);

        var before = host.Hasher.Verifications;
        (await host.PostAsync("/api/session/login", new { password = "wrong password!", recoveryCode = "ZZZZZ-ZZZZZ" })).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);
        var wrongPassword = host.Hasher.Verifications - before;
        before = host.Hasher.Verifications;
        (await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password, recoveryCode = "ZZZZZ-ZZZZZ" }, address: "198.51.100.2"))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var rightPassword = host.Hasher.Verifications - before;

        wrongPassword.ShouldBe(11);
        rightPassword.ShouldBe(wrongPassword);
    }

    [Test]
    public async Task A_server_mode_session_of_an_owner_without_an_authenticator_is_not_accepted()
    {
        var host = await StartServerAsync();
        var code = File.ReadAllText(Path.Combine(_folder!, "setup-code.txt")).Trim();
        var enrolment = await Json(await host.PostAsync("/api/session/setup/authenticator", new { setupCode = code }));
        var setup = await host.PostAsync("/api/session/setup", new
        {
            password = AuthTestHost.Password,
            setupCode = code,
            enrolmentId = enrolment.GetProperty("enrolmentId").GetString(),
            code = CodeNow(enrolment.GetProperty("secret").GetString()!),
        });
        var cookie = AuthTestHost.SessionCookie(setup);
        (await host.GetAsync("/api/session/events/reset", cookie)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await using (var context = TestDatabase.CreateAuthContext())
        {
            await context.Set<OwnerAccount>().ExecuteUpdateAsync(setters => setters
                .SetProperty(owner => owner.ProtectedTotpSecret, (string?)null)
                .SetProperty(owner => owner.TotpLastStep, (long?)null)
                .SetProperty(owner => owner.TotpEnrolledUtc, (DateTime?)null));
        }

        (await host.GetAsync("/api/session/events/reset", cookie)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await host.PostAsync("/api/session/login", new { password = AuthTestHost.Password, code = "123456" })).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_server_mode_owner_without_an_authenticator_stops_the_start()
    {
        await using (var context = TestDatabase.CreateAuthContext())
        {
            context.Add(new OwnerAccount { Id = 1, PasswordHash = "hash", CreatedUtc = DateTime.UtcNow, PasswordChangedUtc = DateTime.UtcNow });
            await context.SaveChangesAsync();
        }

        var failure = await Should.ThrowAsync<InvalidOperationException>(StartServerAsync);

        failure.Message.ShouldBe(KcAuthOptions.ServerOwnerWithoutAuthenticatorMessage);
    }

    private Task<AuthTestHost> StartServerAsync()
    {
        _folder = Path.Combine(Path.GetTempPath(), "kc-auth-" + Guid.NewGuid().ToString("N"));
        var file = Path.Combine(_folder, "setup-code.txt");
        return StartAsync(auth => auth.SetupCodeFile = file, serverMode: true);
    }

    private async Task<AuthTestHost> StartAsync(Action<KcAuthOptions>? configure = null, bool serverMode = false) =>
        _host = await AuthTestHost.StartAsync<AuthOnlyTestDbContext>(
            auth =>
            {
                auth.TotpIssuer = "Test App";
                configure?.Invoke(auth);
            },
            _time,
            common: serverMode
                ? options =>
                {
                    options.Hosting.Mode = KcHostingMode.Server;
                    options.Hosting.PublicOrigin = "https://app.example.org";
                }
                : null,
            serverMode: serverMode);

    private async Task<(string Secret, List<string> Codes)> EnrolAsync(AuthTestHost host, string cookie)
    {
        var enrolment = await Json(await host.PostAsync("/api/session/totp/enrolment", new { }, cookie));
        var secret = enrolment.GetProperty("secret").GetString()!;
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