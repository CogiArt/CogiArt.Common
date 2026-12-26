// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Formats.Cbor;
using System.Net;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Source;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Auth.OwnProof;
using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.AppLink;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using NSec.Cryptography;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// Confirming one action with a passkey: the challenge counts once, for two minutes, for one session, method, path and content; the
/// sign-in itself is never changed with a passkey alone.
/// </summary>
[TestFixture]
[NonParallelizable]
public class PasskeyProofTests
{
    private const string Origin = "http://localhost:5210";
    private const string RpId = "localhost";
    private const string Passkeys = "/" + AuthRoutes.Passkeys;
    private const string Options = "/" + AuthRoutes.PasskeyOptions;
    private const string Challenge = "/" + AuthRoutes.PasskeyProof;
    private const string LinkCodes = "/" + AppLinkRoutes.Codes;
    private const string SharedSettings = "/api/app-link/clients/6f9619ff-8b86-d011-b42d-00c04fc964ff/shared-settings";
    private const string SignInRight = "/api/app-link/clients/6f9619ff-8b86-d011-b42d-00c04fc964ff/sign-in";
    private const string Bound = "/api/test/bound";
    private const string Open = "/api/test/open";
    private const string Unmarked = "/api/test/unmarked";
    private const string ActiveSessions = "owner_session WHERE revoked_utc IS NULL";
    private const string NewPassword = "a new long password";
    private static readonly DateTimeOffset Start = new(2026, 12, 26, 3, 0, 0, TimeSpan.Zero);

    private readonly LogCapture _logs = new();
    private FakeSecurityNotices _notices = null!;
    private AuthTestHost _host = null!;
    private ManualTimeProvider _time = null!;
    private SoftwarePasskey _passkey = null!;
    private byte[] _secret = [];
    private string[] _recoveryCodes = [];
    private string _cookie = string.Empty;

    // The whole flow of this fixture runs as on a computer without the native library.
    [OneTimeSetUp]
    public void WithoutTheNativeLibrary() => NativeLibrary.SetDllImportResolver(
        typeof(SignatureAlgorithm).Assembly, (name, _, _) => throw new DllNotFoundException(name));

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(Start);
        _passkey = new SoftwarePasskey();
        _notices = new FakeSecurityNotices();
        _host = await StartAsync(Origin);
        _cookie = await _host.SetUpOwnerAsync();
        var started = await JsonAsync(await SendAsync(HttpMethod.Post, "/api/session/totp/enrolment", new { }, Password(null)));
        Base32.TryDecode(started.GetProperty("secret").GetString()!, out _secret!).ShouldBeTrue();
        var enrolled = await JsonAsync(await SendAsync(HttpMethod.Post, "/api/session/totp", new { code = Code() }));
        _recoveryCodes = enrolled.GetProperty("recoveryCodes").EnumerateArray().Select(code => code.GetString()!).ToArray();
    }

    [TearDown]
    public async Task TearDown()
    {
        _passkey.Dispose();
        await _host.DisposeAsync();
    }

    [Test]
    public async Task A_passkey_confirms_one_action_once()
    {
        await AddAsync();
        var proof = await ProofAsync(HttpMethod.Post, Bound, new { });

        await ShouldBeAsync(await SendAsync(HttpMethod.Post, Bound, new { }, proof), HttpStatusCode.OK);
        await ShouldRefuseAsync(await SendAsync(HttpMethod.Post, Bound, new { }, proof));

        (await CountAsync("sign_in_event WHERE kind = 10001 AND outcome = 0 AND method = 3")).ShouldBe(1);
        var listed = (await JsonAsync(await SendAsync(HttpMethod.Get, Passkeys))).GetProperty("items")[0];
        listed.GetProperty("name").GetString().ShouldBe("Laptop");
        listed.GetProperty("lastUsedUtc").ValueKind.ShouldNotBe(JsonValueKind.Null);
    }

    [TestCase("PUT", Bound, "a")]
    [TestCase("POST", Bound + "?x=1", "a")]
    [TestCase("POST", Open, "a")]
    [TestCase("POST", Bound, "b")]
    [TestCase("POST", Bound, null)]
    public async Task A_challenge_for_one_action_confirms_no_other(string method, string path, string? text)
    {
        await AddAsync();

        var proof = await ProofAsync(new HttpMethod(method), path, text is null ? null : new { text });
        var answer = await SendAsync(HttpMethod.Post, Bound, new { text = "a" }, proof);

        await ShouldRefuseAsync(answer);
    }

    [Test]
    public async Task The_route_still_reads_the_content_that_was_confirmed()
    {
        await AddAsync();

        var answer = await SendAsync(HttpMethod.Post, Bound, new { text = "a" }, await ProofAsync(HttpMethod.Post, Bound, new { text = "a" }));

        await ShouldBeAsync(answer, HttpStatusCode.OK);
        (await answer.Content.ReadAsStringAsync()).ShouldContain("a");
    }

    [TestCase("/api/test/items/qwen3%3A8b", HttpStatusCode.OK)]
    [TestCase("/api/test/items/a%40b%2Bc%20d?x=%3A", HttpStatusCode.OK)]
    [TestCase("/api/test/items/other", HttpStatusCode.UnprocessableEntity)]
    public async Task A_path_counts_as_the_browser_spells_it(string confirmed, HttpStatusCode status)
    {
        await AddAsync();

        var answer = await SendAsync(
            HttpMethod.Post, status == HttpStatusCode.OK ? confirmed : "/api/test/items/one", null, await ProofAsync(HttpMethod.Post, confirmed, null));

        await ShouldBeAsync(answer, status);
    }

    [Test]
    public async Task A_route_that_asks_only_sometimes_takes_a_passkey()
    {
        await AddAsync();
        object Provider(string address, string? key) => new
        {
            providerId = "cloud", providerName = "Cloud", apiKey = key, requiresApiKey = true, baseUrl = address, isEnabled = false, priority = 1,
        };
        const string providers = "/" + LlmRoutes.Providers;
        const string provider = providers + "/cloud";
        var created = Provider("https://203.0.113.7/v1/", "key-one");
        var moved = Provider("https://203.0.113.8/v1/", "key-two");

        await ShouldBeAsync(await SendAsync(HttpMethod.Post, providers, created, await ProofAsync(HttpMethod.Post, providers, created)), HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Put, provider, moved)).Headers.GetValues(OwnProofTexts.PasskeyHeaderName).ShouldBe([OwnProofTexts.PasskeyOffered]);
        await ShouldRefuseAsync(await SendAsync(HttpMethod.Put, provider, moved, await ProofAsync(HttpMethod.Put, provider, created)));
        (await SendAsync(HttpMethod.Put, provider, moved, await ProofAsync(HttpMethod.Put, provider, moved))).IsSuccessStatusCode.ShouldBeTrue();
    }

    [Test]
    public async Task A_content_beyond_the_limit_is_refused()
    {
        await AddAsync();
        var body = new { text = new string('a', PasskeyDefaults.MaxBodyBytes) };

        var answer = await SendAsync(HttpMethod.Post, Bound, body, await ProofAsync(HttpMethod.Post, Bound, body));

        answer.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        answer.Headers.CacheControl!.NoStore.ShouldBeTrue();
    }

    [TestCase("{}")]
    [TestCase("""{"rawId":"AQ"}""")]
    [TestCase("""{"id":"AQ","rawId":"AQ","type":"public-key","response":{}}""")]
    [TestCase("[]")]
    [TestCase("null")]
    public async Task An_answer_that_lacks_parts_is_refused_on_both_ways(string credential)
    {
        await AddAsync();
        await SqlAsync("UPDATE owner_passkey SET credential_id = '\\x01'");
        var proof = await AnswerAsync(HttpMethod.Post, Bound, new { }, Origin, RpId);
        proof["credential"] = JsonNode.Parse(credential);

        await ShouldRefuseAsync(await SendAsync(HttpMethod.Post, Bound, new { }, Header(new JsonObject { ["passkey"] = proof })));

        var started = await JsonAsync(await SendAsync(HttpMethod.Post, Options, null, NextPassword()));
        var added = await SendAsync(HttpMethod.Post, Passkeys, new
        {
            challengeId = started.GetProperty("challengeId").GetString(), name = "Other", credential = JsonNode.Parse(credential),
        });
        await ShouldBeAsync(added, HttpStatusCode.UnprocessableEntity);
    }

    [Test]
    public async Task Nothing_of_a_passkey_reaches_a_log()
    {
        await AddAsync();
        var answer = await AnswerAsync(HttpMethod.Post, Bound, new { }, Origin, RpId);
        var secrets = new[] { answer["challengeId"]!.GetValue<string>(), answer["credential"]!["response"]!["signature"]!.GetValue<string>() };
        var proof = Header(new JsonObject { ["passkey"] = answer });
        _logs.Clear();

        await ShouldBeAsync(await SendAsync(HttpMethod.Post, Bound, new { }, proof), HttpStatusCode.OK);
        await ShouldRefuseAsync(await SendAsync(HttpMethod.Post, Bound, new { }, proof));

        var logged = _logs.AllText.ToList();
        logged.ShouldNotBeEmpty();
        foreach (var secret in secrets.Append(proof[(OwnProofTexts.Scheme.Length + 1)..]))
        {
            logged.ShouldAllBe(line => !line.Contains(secret, StringComparison.Ordinal));
        }
    }

    [Test]
    public async Task The_reset_of_the_owner_removes_the_passkeys()
    {
        await AddAsync();

        await using (var scope = _host.App.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IOwnerReset>().ResetAsync(_time.GetUtcNow().UtcDateTime);
        }

        (await CountAsync("owner_passkey")).ShouldBe(0);
        (await CountAsync("sign_in_event WHERE kind = 18 AND outcome = 0")).ShouldBe(1);
        ShouldBeTold(OwnerSecurityNoticeKind.PasskeyAdded, OwnerSecurityNoticeKind.PasskeyRemoved);
    }

    [Test]
    public async Task A_sign_in_with_a_recovery_code_removes_the_passkeys_and_the_log_says_so()
    {
        await AddAsync();
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));

        var wrong = await _host.PostAsync("/api/session/login", new { password = AuthTestHost.Password, recoveryCode = "AAAAA-AAAAA" });
        wrong.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await CountAsync("owner_passkey")).ShouldBe(1);

        await ShouldBeAsync(
            await _host.PostAsync("/api/session/login", new { password = AuthTestHost.Password, recoveryCode = _recoveryCodes[0] }), HttpStatusCode.NoContent);

        (await CountAsync("owner_passkey")).ShouldBe(0);
        (await CountAsync("sign_in_event WHERE kind = 18 AND outcome = 0")).ShouldBe(1);
        (await CountAsync("owner_recovery_code WHERE used_utc IS NOT NULL")).ShouldBe(1);
        ShouldBeTold(OwnerSecurityNoticeKind.PasskeyAdded, OwnerSecurityNoticeKind.PasskeyRemoved);
        // After an ordinary sign-in they are set up anew.
        await SignInAgainAsync();
        await ShouldBeAsync(await TryAddAsync(_passkey, Origin, RpId), HttpStatusCode.Created);
    }

    [Test]
    public async Task A_way_back_in_ends_the_waiting_challenges_of_every_session()
    {
        await AddAsync();
        var waiting = new List<(string Cookie, object Body, string Proof)>();
        for (var session = 0; session < 2; session++)
        {
            await SignInAgainAsync();
            var started = await JsonAsync(await SendAsync(HttpMethod.Post, Options, null, NextPassword()));
            using var other = new SoftwarePasskey();
            var body = new
            {
                challengeId = started.GetProperty("challengeId").GetString(), name = "Other",
                credential = other.Register(started.GetProperty("options").GetRawText(), Origin, RpId),
            };
            waiting.Add((_cookie, body, await ProofAsync(HttpMethod.Post, Bound, new { })));
        }

        await ShouldBeAsync(await SignInWithRecoveryCodeAsync(), HttpStatusCode.NoContent);

        foreach (var (cookie, body, proof) in waiting)
        {
            _cookie = cookie;
            await ShouldBeAsync(await SendAsync(HttpMethod.Post, Bound, new { }, proof), HttpStatusCode.Unauthorized);
        }

        // The challenges have ended by themselves, not only with their sessions.
        await SqlAsync("UPDATE owner_session SET revoked_utc = NULL");
        foreach (var (cookie, body, proof) in waiting)
        {
            _cookie = cookie;
            await ShouldRefuseAsync(await SendAsync(HttpMethod.Post, Bound, new { }, proof));
            await ShouldBeAsync(await SendAsync(HttpMethod.Post, Passkeys, body), HttpStatusCode.UnprocessableEntity);
        }

        (await CountAsync("owner_passkey")).ShouldBe(0);
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(false, false)]
    public async Task A_try_with_a_wrong_password_or_code_ends_no_session_and_removes_nothing(bool passwordRight, bool codeRight)
    {
        await AddAsync();

        var tried = await _host.PostAsync("/api/session/login", new
        {
            password = passwordRight ? AuthTestHost.Password : "wrong password!",
            recoveryCode = codeRight ? _recoveryCodes[0] : "AAAAA-AAAAA",
        });

        await ShouldBeAsync(tried, HttpStatusCode.Unauthorized);
        (await CountAsync(ActiveSessions)).ShouldBe(1);
        (await CountAsync("owner_passkey")).ShouldBe(1);
        (await CountAsync("owner_recovery_code WHERE used_utc IS NOT NULL")).ShouldBe(0);
        ShouldBeTold(OwnerSecurityNoticeKind.PasskeyAdded);
        await ShouldBeAsync(await SendAsync(HttpMethod.Get, Passkeys, null), HttpStatusCode.OK);
    }

    [Test]
    public async Task A_way_back_in_succeeds_with_all_places_taken_and_ends_every_other_session()
    {
        await AddAsync();
        await SqlAsync(
            "INSERT INTO owner_session SELECT (jsonb_populate_record(s, jsonb_build_object("
            + "'id', gen_random_uuid(), 'token_hash', md5(n::text) || md5(n::text)))).* "
            + $"FROM owner_session s, generate_series(2, {OwnerSessionDefaults.MaxActive}) n");
        (await CountAsync(ActiveSessions)).ShouldBe(OwnerSessionDefaults.MaxActive);

        await ShouldBeAsync(await SignInWithRecoveryCodeAsync(), HttpStatusCode.NoContent);

        (await CountAsync(ActiveSessions)).ShouldBe(1);
        (await CountAsync($"{ActiveSessions} AND recovery_restricted")).ShouldBe(1);
        (await CountAsync("owner_passkey")).ShouldBe(0);
        (await CountAsync("owner_recovery_code WHERE used_utc IS NOT NULL")).ShouldBe(1);
        await ShouldBeAsync(await SendAsync(HttpMethod.Get, Passkeys, null), HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task The_first_sign_in_at_the_house_removes_the_passkeys_and_the_log_says_so()
    {
        await AddAsync();
        var now = _time.GetUtcNow().UtcDateTime;
        var atHouse = new CogiArtCommonOptions();
        atHouse.Auth.SignInAtHouse = true;

        await using var scope = _host.App.Services.CreateAsyncScope();
        var notifier = scope.ServiceProvider.GetRequiredService<OwnerSecurityNotifier>();
        (await UseAsync(async context =>
        {
            var version = await context.Set<OwnerAccount>().Select(owner => owner.CredentialVersion).SingleAsync();
            var session = new OwnerSession
            {
                Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, TokenHash = new string('a', 64), AuthMethod = OwnerAuthMethod.Linked,
                CreatedUtc = now, LastSeenUtc = now, AuthenticatedUtc = now, IdleExpiresUtc = now.AddHours(1), AbsoluteExpiresUtc = now.AddDays(1),
            };
            return await new OwnerSessionRepository<PasskeyTestDbContext>(
                (PasskeyTestDbContext)context, options: Microsoft.Extensions.Options.Options.Create(atHouse), notifier: notifier).AddAsync(session, version, OwnerSessionDefaults.MaxActive, null);
        })).ShouldBeTrue();

        (await CountAsync("owner_passkey")).ShouldBe(0);
        (await CountAsync($"sign_in_event WHERE kind = 18 AND outcome = 0 AND method = {(int)OwnerAuthMethod.Linked}")).ShouldBe(1);
        ShouldBeTold(OwnerSecurityNoticeKind.PasskeyAdded, OwnerSecurityNoticeKind.PasskeyRemoved);
    }

    [Test]
    public async Task The_removal_deletes_the_passkeys_itself_and_leaves_the_owner()
    {
        await AddAsync();

        await UseAsync(async context =>
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            await PasskeyRemoval.RemoveAllAsync(context, _time.GetUtcNow().UtcDateTime, method: null, device: null);
            await transaction.CommitAsync();
            return true;
        });

        (await CountAsync("owner_passkey")).ShouldBe(0);
        (await CountAsync("owner_account")).ShouldBe(1);
        (await CountAsync("sign_in_event WHERE kind = 18")).ShouldBe(1);
    }

    [TestCase("packed", "")]
    [TestCase("packed", "alg sig x5c")]
    [TestCase("packed", "alg sig")]
    [TestCase("tpm", "")]
    [TestCase("tpm", "ver alg sig x5c certInfo pubArea")]
    [TestCase("android-key", "")]
    [TestCase("android-key", "alg sig x5c")]
    [TestCase("android-safetynet", "ver response")]
    [TestCase("apple", "x5c")]
    [TestCase("apple-appattest", "x5c receipt")]
    [TestCase("fido-u2f", "sig x5c")]
    [TestCase("none", "sig")]
    [TestCase("unknown", "")]
    [TestCase("", "")]
    [TestCase("none", null)]
    public async Task An_attestation_that_cannot_be_read_is_refused(string format, string? members)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var certificate = new CertificateRequest("CN=test", key, HashAlgorithmName.SHA256)
            .CreateSelfSigned(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddYears(100));
        foreach (var garbage in new[] { [], [0x30], new byte[200], certificate.RawData })
        {
            var started = await JsonAsync(await SendAsync(HttpMethod.Post, Options, null, NextPassword()));
            using var other = new SoftwarePasskey();
            var credential = other.Register(
                started.GetProperty("options").GetRawText(), Origin, RpId, format, writer => WriteStatement(writer, members, garbage));

            await ShouldBeAsync(
                await SendAsync(HttpMethod.Post, Passkeys, new { challengeId = started.GetProperty("challengeId").GetString(), name = "Other", credential }),
                HttpStatusCode.UnprocessableEntity);
        }
    }

    // CBOR maps: empty; key type only; no key type; a text as key type or algorithm; numbers as coordinates; an RSA key without its numbers.
    [TestCase("A0")]
    [TestCase("A10102")]
    [TestCase("A10326")]
    [TestCase("A201020326")]
    [TestCase("A2016161" + "0326")]
    [TestCase("A20102" + "036161")]
    [TestCase("A50102032620012101" + "2201")]
    [TestCase("A20103" + "03390100")]
    [TestCase("01")]
    [TestCase("")]
    public async Task A_public_key_that_cannot_be_read_is_refused(string publicKey)
    {
        using var other = new SoftwarePasskey { PublicKey = Convert.FromHexString(publicKey) };

        await ShouldBeAsync(await TryAddAsync(other, Origin, RpId), HttpStatusCode.UnprocessableEntity);
    }

    [TestCase("")]
    [TestCase("AA")]
    [TestCase("oA")]
    [TestCase("o2NmbXRkbm9uZWdhdHRTdG10oGhhdXRoRGF0YUA")]
    [TestCase("gICA")]
    public async Task An_attestation_object_that_cannot_be_read_is_refused(string attestationObject)
    {
        var started = await JsonAsync(await SendAsync(HttpMethod.Post, Options, null, NextPassword()));
        var credential = _passkey.Register(started.GetProperty("options").GetRawText(), Origin, RpId);
        credential["response"]!["attestationObject"] = attestationObject;

        await ShouldBeAsync(
            await SendAsync(HttpMethod.Post, Passkeys, new { challengeId = started.GetProperty("challengeId").GetString(), name = "Other", credential }),
            HttpStatusCode.UnprocessableEntity);
    }

    [Test]
    public async Task When_the_removal_fails_the_recovery_code_stays_unused()
    {
        await AddAsync();
        await SqlAsync("CREATE FUNCTION pg_temp_refuse() RETURNS trigger LANGUAGE plpgsql AS 'BEGIN RAISE EXCEPTION ''no''; END'");
        await SqlAsync("CREATE TRIGGER refuse BEFORE DELETE ON owner_passkey FOR EACH ROW EXECUTE FUNCTION pg_temp_refuse()");
        try
        {
            await Should.ThrowAsync<Exception>(async () => (await _host.PostAsync(
                "/api/session/login", new { password = AuthTestHost.Password, recoveryCode = _recoveryCodes[0] })).EnsureSuccessStatusCode());
        }
        finally
        {
            await SqlAsync("DROP TRIGGER refuse ON owner_passkey");
            await SqlAsync("DROP FUNCTION pg_temp_refuse()");
        }

        (await CountAsync("owner_passkey")).ShouldBe(1);
        (await CountAsync(ActiveSessions)).ShouldBe(1);
        (await CountAsync($"{ActiveSessions} AND NOT recovery_restricted")).ShouldBe(1);
        (await CountAsync("owner_recovery_code WHERE used_utc IS NOT NULL")).ShouldBe(0);
    }

    [Test]
    public async Task A_password_changed_with_password_and_authenticator_keeps_the_passkeys()
    {
        await AddAsync();

        await ShouldBeAsync(
            await SendAsync(HttpMethod.Post, "/api/session/password", new { newPassword = NewPassword }, NextPassword()), HttpStatusCode.NoContent);

        (await CountAsync("owner_passkey")).ShouldBe(1);
        (await CountAsync("sign_in_event WHERE kind = 18")).ShouldBe(0);
        await ShouldBeAsync(await SendAsync(HttpMethod.Post, Bound, new { }, await ProofAsync(HttpMethod.Post, Bound, new { })), HttpStatusCode.OK);
    }

    [Test]
    public async Task An_algorithm_without_its_native_library_is_refused_and_the_app_goes_on()
    {
        Should.Throw<Exception>(() => SignatureAlgorithm.Ed25519.ToString()).ShouldBeAssignableTo<PlatformNotSupportedException>();
        await AddAsync();
        await SqlAsync($"UPDATE owner_passkey SET public_key = '\\x{Convert.ToHexString(SoftwarePasskey.Ed25519Key())}'");

        await ShouldRefuseAsync(await SendAsync(HttpMethod.Post, Bound, new { }, await ProofAsync(HttpMethod.Post, Bound, new { })));

        await ShouldBeAsync(await SendAsync(HttpMethod.Post, Bound, new { }, NextPassword()), HttpStatusCode.OK);
    }

    [TestCase("A0")]
    [TestCase("A10102")]
    [TestCase("01")]
    [TestCase("")]
    public async Task A_stored_public_key_that_cannot_be_read_is_refused(string publicKey)
    {
        await AddAsync();
        await SqlAsync($"UPDATE owner_passkey SET public_key = '\\x{publicKey}'");

        await ShouldRefuseAsync(await SendAsync(HttpMethod.Post, Bound, new { }, await ProofAsync(HttpMethod.Post, Bound, new { })));
    }

    [Test]
    public async Task An_action_without_content_is_confirmed_too()
    {
        await AddAsync();

        await ShouldBeAsync(await SendAsync(HttpMethod.Post, Open, null, await ProofAsync(HttpMethod.Post, Open, null)), HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_challenge_ends_after_two_minutes()
    {
        await AddAsync();
        var proof = await ProofAsync(HttpMethod.Post, Bound, new { });

        _time.Advance(TimeSpan.FromMinutes(PasskeyDefaults.ChallengeMinutes));

        await ShouldRefuseAsync(await SendAsync(HttpMethod.Post, Bound, new { }, proof));
    }

    [Test]
    public async Task A_challenge_counts_only_in_its_session()
    {
        await AddAsync();
        var proof = await ProofAsync(HttpMethod.Post, Bound, new { });
        await SignInAgainAsync();

        await ShouldRefuseAsync(await SendAsync(HttpMethod.Post, Bound, new { }, proof));
    }

    [Test]
    public async Task A_change_of_the_sign_in_ends_a_waiting_challenge()
    {
        await AddAsync();
        var proof = await ProofAsync(HttpMethod.Post, Bound, new { });
        await SqlAsync("UPDATE owner_account SET credential_version = credential_version + 1");

        await ShouldRefuseAsync(await SendAsync(HttpMethod.Post, Bound, new { }, proof));
    }

    [TestCase("http://localhost:5211", RpId, true, false)]
    [TestCase("http://127.0.0.1:5210", RpId, true, false)]
    [TestCase(Origin, "example.org", true, false)]
    [TestCase(Origin, RpId, false, false)]
    [TestCase(Origin, RpId, true, true)]
    public async Task An_answer_from_elsewhere_without_user_verification_or_in_a_frame_is_refused(
        string origin, string rpId, bool verifiesUser, bool framed)
    {
        await AddAsync();
        _passkey.VerifiesUser = verifiesUser;
        _passkey.CrossOrigin = framed;

        await ShouldRefuseAsync(await SendAsync(HttpMethod.Post, Bound, new { }, await ProofAsync(HttpMethod.Post, Bound, new { }, origin, rpId)));
        await ShouldBeAsync(await TryAddAsync(new SoftwarePasskey { VerifiesUser = verifiesUser, CrossOrigin = framed }, origin, rpId), HttpStatusCode.UnprocessableEntity);
    }

    [Test]
    public async Task Both_ways_demand_user_verification_in_the_options()
    {
        var adding = await JsonAsync(await SendAsync(HttpMethod.Post, Options, null, NextPassword()));
        adding.GetProperty("options").GetProperty("authenticatorSelection").GetProperty("userVerification").GetString().ShouldBe("required");
        await AddAsync();

        var confirming = await JsonAsync(await SendAsync(HttpMethod.Post, Challenge, new { method = "POST", path = Bound }));

        confirming.GetProperty("options").GetProperty("userVerification").GetString().ShouldBe("required");
    }

    [Test]
    public async Task A_counter_that_stands_still_and_an_unknown_passkey_are_refused()
    {
        await AddAsync();
        await ShouldBeAsync(await SendAsync(HttpMethod.Post, Bound, new { }, await ProofAsync(HttpMethod.Post, Bound, new { })), HttpStatusCode.OK);
        _passkey.SignCount--;

        await ShouldRefuseAsync(await SendAsync(HttpMethod.Post, Bound, new { }, await ProofAsync(HttpMethod.Post, Bound, new { })));

        await SqlAsync("UPDATE owner_passkey SET credential_id = '\\x01'");
        await ShouldRefuseAsync(await SendAsync(HttpMethod.Post, Bound, new { }, await ProofAsync(HttpMethod.Post, Bound, new { })));
    }

    [Test]
    public async Task A_passkey_together_with_the_password_is_refused()
    {
        await AddAsync();
        var credential = await AnswerAsync(HttpMethod.Post, Bound, new { }, Origin, RpId);

        await ShouldRefuseAsync(await SendAsync(HttpMethod.Post, Bound, new { }, Header(new JsonObject { ["password"] = AuthTestHost.Password, ["passkey"] = credential })));
    }

    [TestCase("POST", "/api/session/password")]
    [TestCase("POST", "/api/session/totp/enrolment")]
    [TestCase("POST", "/api/session/totp/disable")]
    [TestCase("POST", "/api/session/recovery-codes")]
    [TestCase("POST", Options)]
    [TestCase("DELETE", Passkeys + "/6f9619ff-8b86-d011-b42d-00c04fc964ff")]
    [TestCase("POST", Unmarked)]
    public async Task The_sign_in_is_never_changed_with_a_passkey_alone(string method, string path)
    {
        await AddAsync();
        var before = await StateAsync();
        var body = path.EndsWith("password", StringComparison.Ordinal) ? new { newPassword = NewPassword } : (object)new { };

        var bare = await SendAsync(new HttpMethod(method), path, body);
        var answer = await SendAsync(new HttpMethod(method), path, body, await ProofAsync(new HttpMethod(method), path, body));

        bare.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        bare.Headers.Contains(OwnProofTexts.PasskeyHeaderName).ShouldBeFalse();
        await ShouldBeAsync(answer, HttpStatusCode.Forbidden);
        (await answer.Content.ReadAsStringAsync()).ShouldContain(OwnProofTexts.PasswordAndCodeRequiredTitle);
        (await StateAsync()).ShouldBe(before);
    }

    [TestCase("POST", LinkCodes)]
    [TestCase("PUT", SignInRight)]
    [TestCase("POST", SharedSettings)]
    public async Task Lasting_access_is_given_with_password_and_code(string method, string path)
    {
        await AddAsync();
        var waiting = await CountAsync("app_link_client");

        var bare = await SendAsync(new HttpMethod(method), path, new { });
        var answer = await SendAsync(new HttpMethod(method), path, new { }, await ProofAsync(new HttpMethod(method), path, new { }));

        bare.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        bare.Headers.Contains(OwnProofTexts.PasskeyHeaderName).ShouldBeFalse();
        await ShouldBeAsync(answer, HttpStatusCode.Forbidden);
        (await answer.Content.ReadAsStringAsync()).ShouldContain(OwnProofTexts.PasswordAndCodeRequiredTitle);
        (await CountAsync("app_link_client")).ShouldBe(waiting);
        var proven = await SendAsync(new HttpMethod(method), path, new { }, NextPassword());
        await ShouldBeAsync(proven, path == LinkCodes ? HttpStatusCode.OK : HttpStatusCode.NotFound);
    }

    [Test]
    public async Task The_answer_to_one_challenge_counts_for_no_other()
    {
        await AddAsync();
        var first = await AnswerAsync(HttpMethod.Post, Bound, new { }, Origin, RpId);
        var second = await AnswerAsync(HttpMethod.Post, Bound, new { }, Origin, RpId);
        var mixed = new JsonObject { ["challengeId"] = first["challengeId"]!.DeepClone(), ["credential"] = second["credential"]!.DeepClone() };

        await ShouldRefuseAsync(await SendAsync(HttpMethod.Post, Bound, new { }, Header(new JsonObject { ["passkey"] = mixed })));

        await ShouldBeAsync(await SendAsync(HttpMethod.Post, Bound, new { }, Header(new JsonObject { ["passkey"] = second })), HttpStatusCode.OK);
    }

    [Test]
    public async Task The_answer_to_one_challenge_adds_no_passkey_for_another()
    {
        var first = await JsonAsync(await SendAsync(HttpMethod.Post, Options, null, NextPassword()));
        var second = await JsonAsync(await SendAsync(HttpMethod.Post, Options, null, NextPassword()));
        var credential = _passkey.Register(second.GetProperty("options").GetRawText(), Origin, RpId);

        await ShouldBeAsync(
            await SendAsync(HttpMethod.Post, Passkeys, new { challengeId = first.GetProperty("challengeId").GetString(), name = "Laptop", credential }),
            HttpStatusCode.UnprocessableEntity);
        (await CountAsync("owner_passkey")).ShouldBe(0);
        _notices.Told.ShouldBeEmpty();

        await ShouldBeAsync(
            await SendAsync(HttpMethod.Post, Passkeys, new { challengeId = second.GetProperty("challengeId").GetString(), name = "Laptop", credential }),
            HttpStatusCode.Created);
    }

    [Test]
    public void No_route_of_the_sign_in_and_none_that_gives_lasting_access_takes_a_passkey_and_every_other_that_asks_for_a_proof_does()
    {
        var endpoints = _host.App.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();
        var taking = endpoints.Where(endpoint => endpoint.Metadata.GetMetadata<KcPasskeyProofMetadata>() is not null).Select(Route).ToList();

        taking.Where(route => route.StartsWith(AuthRoutes.State, StringComparison.Ordinal)).ShouldBeEmpty();
        endpoints.Where(endpoint => endpoint.Metadata.GetMetadata<KcFreshSignInMetadata>() is not null).Select(Route)
            .Where(route => !route.StartsWith(AuthRoutes.State, StringComparison.Ordinal) && "/" + route != Unmarked)
            .Except(taking).ShouldBe([AppLinkRoutes.Codes, AppLinkRoutes.ClientSharedSettings, SignInRoutes.Right], ignoreOrder: true);
        KcWriteKinds.Unclassified(_host.App.Services.GetRequiredService<EndpointDataSource>().Endpoints)
            .Where(route => route.Contains(AuthRoutes.Passkeys, StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [Test]
    public async Task A_restricted_session_has_no_passkeys()
    {
        await AddAsync();
        var proof = await ProofAsync(HttpMethod.Post, Open, null);
        await SqlAsync("UPDATE owner_session SET recovery_restricted = true");

        foreach (var (method, path) in new[]
                 {
                     (HttpMethod.Get, Passkeys), (HttpMethod.Post, Options), (HttpMethod.Post, Passkeys), (HttpMethod.Post, Challenge),
                     (HttpMethod.Delete, Passkeys + "/6f9619ff-8b86-d011-b42d-00c04fc964ff"),
                 })
        {
            var closed = await SendAsync(method, path, method == HttpMethod.Get ? null : new { }, NextPassword());
            closed.StatusCode.ShouldBe(HttpStatusCode.Forbidden, $"{method} {path}");
            closed.Headers.Contains(KcRecoveryRestriction.HeaderName).ShouldBeTrue($"{method} {path}");
        }

        var bare = await SendAsync(HttpMethod.Post, Open);
        bare.Headers.Contains(OwnProofTexts.PasskeyHeaderName).ShouldBeFalse();
        var answer = await SendAsync(HttpMethod.Post, Open, null, proof);
        await ShouldBeAsync(answer, HttpStatusCode.Forbidden);
        (await answer.Content.ReadAsStringAsync()).ShouldContain(OwnProofTexts.PasswordAndCodeRequiredTitle);
    }

    [Test]
    public async Task Failed_answers_lock_the_passkey_and_never_password_and_code()
    {
        await AddAsync();
        for (var attempt = 0; attempt < AuthThrottleDefaults.StepUpMaxFailures; attempt++)
        {
            await ShouldRefuseAsync(await SendAsync(HttpMethod.Post, Bound, new { }, Header(new JsonObject { ["passkey"] = new JsonObject() })));
        }

        var locked = await SendAsync(HttpMethod.Post, Bound, new { }, await ProofAsync(HttpMethod.Post, Bound, new { }));

        locked.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        locked.Headers.RetryAfter.ShouldNotBeNull();
        await ShouldBeAsync(await SendAsync(HttpMethod.Post, Bound, new { }, NextPassword()), HttpStatusCode.OK);
    }

    [Test]
    public async Task A_passkey_is_offered_only_when_there_is_one()
    {
        var without = await SendAsync(HttpMethod.Post, Bound, new { });
        await ShouldBeAsync(await SendAsync(HttpMethod.Post, Challenge, new { method = "POST", path = Bound }), HttpStatusCode.NotFound);
        await AddAsync();

        var with = await SendAsync(HttpMethod.Post, Bound, new { });

        without.Headers.Contains(OwnProofTexts.PasskeyHeaderName).ShouldBeFalse();
        with.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        with.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([OwnProofTexts.HeaderValue]);
        with.Headers.GetValues(OwnProofTexts.PasskeyHeaderName).ShouldBe([OwnProofTexts.PasskeyOffered]);
    }

    [Test]
    public async Task Without_an_authenticator_a_passkey_confirms_nothing()
    {
        await AddAsync();
        var proof = await ProofAsync(HttpMethod.Post, Bound, new { });
        await SqlAsync("UPDATE owner_account SET protected_totp_secret = NULL, totp_enrolled_utc = NULL, totp_last_step = NULL");

        await ShouldBeAsync(await SendAsync(HttpMethod.Post, Bound, new { }, proof), HttpStatusCode.Conflict);
    }

    [Test]
    public async Task A_name_that_breaks_a_rule_does_not_use_up_the_challenge()
    {
        var started = await JsonAsync(await SendAsync(HttpMethod.Post, Options, null, NextPassword()));
        var credential = _passkey.Register(started.GetProperty("options").GetRawText(), Origin, RpId);
        var challengeId = started.GetProperty("challengeId").GetString();

        await ShouldBeAsync(await SendAsync(HttpMethod.Post, Passkeys, new { challengeId, name = " ", credential }), HttpStatusCode.BadRequest);
        await ShouldBeAsync(await SendAsync(HttpMethod.Post, Passkeys, new { challengeId, name = "Phone", credential }), HttpStatusCode.Created);
        await ShouldBeAsync(await SendAsync(HttpMethod.Post, Passkeys, new { challengeId, name = "Phone", credential }), HttpStatusCode.UnprocessableEntity);
        (await CountAsync("sign_in_event WHERE kind = 17 AND outcome = 0")).ShouldBe(1);
    }

    [Test]
    public async Task A_passkey_is_added_only_in_the_session_that_proved_itself_and_only_once()
    {
        var started = await JsonAsync(await SendAsync(HttpMethod.Post, Options, null, NextPassword()));
        var credential = _passkey.Register(started.GetProperty("options").GetRawText(), Origin, RpId);
        await SignInAgainAsync();

        await ShouldBeAsync(
            await SendAsync(HttpMethod.Post, Passkeys, new { challengeId = started.GetProperty("challengeId").GetString(), name = "Other", credential }),
            HttpStatusCode.UnprocessableEntity);
        await AddAsync();
        await ShouldBeAsync(await TryAddAsync(_passkey, Origin, RpId), HttpStatusCode.Conflict);
        (await CountAsync("owner_passkey")).ShouldBe(1);
    }

    [Test]
    public async Task A_challenge_for_an_action_adds_no_passkey()
    {
        await AddAsync();
        var started = await JsonAsync(await SendAsync(HttpMethod.Post, Challenge, new { method = "POST", path = Passkeys }));
        using var other = new SoftwarePasskey();
        var options = JsonNode.Parse(started.GetProperty("options").GetRawText())!.AsObject();
        options["user"] = new JsonObject { ["id"] = "AAAA" };

        var answer = await SendAsync(
            HttpMethod.Post, Passkeys,
            new { challengeId = started.GetProperty("challengeId").GetString(), name = "Other", credential = other.Register(options.ToJsonString(), Origin, RpId) });

        await ShouldBeAsync(answer, HttpStatusCode.UnprocessableEntity);
    }

    [Test]
    public void A_challenge_for_adding_and_one_for_an_action_are_never_taken_for_each_other()
    {
        var store = new PasskeyChallengeStore(_time);
        var session = Guid.NewGuid();
        var action = PasskeyAction.Of("POST", Bound, null);
        string Add(PasskeyAction? made) => store.Add(new PendingPasskeyChallenge(session, 1, 0, made, "{}", _time.GetUtcNow().UtcDateTime.AddMinutes(1)));

        store.Take(Add(action), session, null).ShouldBeNull();
        store.Take(Add(null), session, action).ShouldBeNull();
        store.Take(Add(null), session, null).ShouldNotBeNull();
        store.Take(Add(action), session, action).ShouldNotBeNull();
    }

    [Test]
    public async Task A_passkey_is_removed_with_password_and_code_and_then_confirms_nothing()
    {
        await AddAsync();
        var id = (await JsonAsync(await SendAsync(HttpMethod.Get, Passkeys))).GetProperty("items")[0].GetProperty("id").GetString();
        var proof = await ProofAsync(HttpMethod.Post, Bound, new { });

        await ShouldBeAsync(await SendAsync(HttpMethod.Delete, $"{Passkeys}/{id}", null, NextPassword()), HttpStatusCode.NoContent);

        await ShouldRefuseAsync(await SendAsync(HttpMethod.Post, Bound, new { }, proof));
        await ShouldBeAsync(await SendAsync(HttpMethod.Delete, $"{Passkeys}/{id}", null, NextPassword()), HttpStatusCode.NotFound);
        (await CountAsync("sign_in_event WHERE kind = 18 AND outcome = 0")).ShouldBe(1);
        ShouldBeTold(OwnerSecurityNoticeKind.PasskeyAdded, OwnerSecurityNoticeKind.PasskeyRemoved);
        _notices.Told.Select(told => told.Id).Distinct().Count().ShouldBe(2);
    }

    [TestCase("post", Bound, null)]
    [TestCase("POST", "https://elsewhere.test/x", null)]
    [TestCase("POST", Bound, "short")]
    [TestCase(null, Bound, null)]
    public async Task An_action_that_cannot_be_read_gets_no_challenge(string? method, string path, string? bodySha256) =>
        await ShouldBeAsync(await SendAsync(HttpMethod.Post, Challenge, new { method, path, bodySha256 }), HttpStatusCode.BadRequest);

    [Test]
    public void The_longest_answer_fits_the_header()
    {
        const int RsaSignatureBytes = 256;
        using var longest = new SoftwarePasskey { CredentialId = new byte[PasskeyDefaults.CredentialIdMaxBytes] };
        var origin = "https://" + new string('a', 60) + "." + new string('b', 60) + ".example.org";
        var challenge = Base64Url.EncodeToString(new byte[64]);
        longest.UserHandle = Base64Url.EncodeToString(new byte[PasskeyDefaults.UserHandleBytes]);
        var credential = longest.Assert($$"""{"challenge":"{{challenge}}"}""", origin, "example.org");
        credential["response"]!["signature"] = Base64Url.EncodeToString(new byte[RsaSignatureBytes]);

        Header(new JsonObject { ["passkey"] = new JsonObject { ["challengeId"] = Base64Url.EncodeToString(new byte[32]), ["credential"] = credential } })
            .Length.ShouldBeLessThanOrEqualTo(OwnProofTexts.MaxHeaderLength);
    }

    [Test]
    public async Task Without_an_origin_there_are_no_passkey_routes()
    {
        await _host.DisposeAsync();
        _host = await StartAsync(null);

        (await SendAsync(HttpMethod.Get, Passkeys)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var answer = await SendAsync(HttpMethod.Post, Open, null, Header(new JsonObject { ["passkey"] = new JsonObject() }));

        await ShouldBeAsync(answer, HttpStatusCode.Forbidden);
        (await answer.Content.ReadAsStringAsync()).ShouldContain(OwnProofTexts.PasswordAndCodeRequiredTitle);
    }

    [Test]
    public async Task The_origin_needs_the_own_proof_its_table_and_a_valid_address()
    {
        (await Should.ThrowAsync<Exception>(() => StartAsync("http://127.0.0.1:5210"))).ToString().ShouldContain(KcAuthOptions.InvalidPasskeyOriginMessage);
        (await Should.ThrowAsync<Exception>(() => AuthTestHost.StartAsync(auth => auth.PasskeyOrigin = Origin))).ToString()
            .ShouldContain(KcAuthOptions.PasskeyWithoutOwnProofMessage);
        (await Should.ThrowAsync<Exception>(() => AuthTestHost.StartAsync(auth =>
        {
            auth.OwnProofPerAction = true;
            auth.PasskeyOrigin = Origin;
        }))).ToString().ShouldContain(CogiArtCommonModelCheck.PasskeysWithoutTableMessage);
    }

    [TestCase("https://app.example.org", true)]
    [TestCase("https://other.example.org", false)]
    [TestCase("https://app.example.org:8443", false)]
    public async Task In_the_server_mode_the_origin_is_the_public_one(string origin, bool starts)
    {
        await _host.DisposeAsync();
        if (starts)
        {
            _host = await StartAsync(origin, server: true);
        }
        else
        {
            (await Should.ThrowAsync<Exception>(() => StartAsync(origin, server: true))).ToString().ShouldContain(KcAuthOptions.PasskeyOriginNotPublicOriginMessage);
        }
    }

    private Task<AuthTestHost> StartAsync(string? origin, bool server = false) => AuthTestHost.StartAsync<PasskeyTestDbContext>(
        auth =>
        {
            auth.OwnProofPerAction = true;
            auth.PasskeyOrigin = origin;
            auth.SetupCodeFile = server ? Path.Combine(Path.GetTempPath(), "kc-passkey-" + Guid.NewGuid().ToString("N"), "code.txt") : null;
        },
        _time,
        logs: _logs,
        common: options =>
        {
            options.Hosting.Mode = server ? KcHostingMode.Server : KcHostingMode.Local;
            options.Hosting.PublicOrigin = server ? "https://App.example.org/" : null;
            options.Llm.Enabled = true;
            options.Llm.SecretPurpose = TestHost.TestSecretPurpose;
            options.AppLink.SourceEnabled = true;
            AppLinkSourceHost.Valid(options.AppLink);
        },
        map: app =>
        {
            app.MapCogiArtCommonLlm((endpoint, _) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName));
            app.MapCogiArtCommonAppLinkSource(KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, (_, _) => { });
            app.MapCogiArtCommonSignInRight(KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, (_, _) => { });
            app.MapPost(Bound, (JsonElement body) => Results.Json(body)).RequireScheme(KcAuthOptions.DefaultSchemeName)
                .RequireFreshOwnerSignIn().AllowPasskeyProof();
            app.MapPost("/api/test/items/{id}", (string id) => Results.Ok(id)).RequireScheme(KcAuthOptions.DefaultSchemeName)
                .RequireFreshOwnerSignIn().AllowPasskeyProof();
            app.MapPost(Open, () => Results.NoContent()).RequireScheme(KcAuthOptions.DefaultSchemeName).RequireFreshOwnerSignIn().AllowPasskeyProof();
            app.MapPost(Unmarked, () => Results.NoContent()).RequireScheme(KcAuthOptions.DefaultSchemeName).RequireFreshOwnerSignIn();
        },
        services: services =>
        {
            services.WithoutModelInstaller().AddCogiArtCommonLibrarySourcePorts();
            services.AddCogiArtCommonSignInSource<PasskeyTestDbContext>();
            services.AddSingleton<IOwnerSecurityNotices>(_notices);
        },
        serverMode: server);

    private async Task AddAsync() => await ShouldBeAsync(await TryAddAsync(_passkey, Origin, RpId), HttpStatusCode.Created);

    private async Task<HttpResponseMessage> TryAddAsync(SoftwarePasskey passkey, string origin, string rpId)
    {
        var started = await JsonAsync(await SendAsync(HttpMethod.Post, Options, null, NextPassword()));
        return await SendAsync(HttpMethod.Post, Passkeys, new
        {
            challengeId = started.GetProperty("challengeId").GetString(),
            name = "Laptop",
            credential = passkey.Register(started.GetProperty("options").GetRawText(), origin, rpId),
        });
    }

    private async Task<string> ProofAsync(HttpMethod method, string path, object? body, string origin = Origin, string rpId = RpId) =>
        Header(new JsonObject { ["passkey"] = await AnswerAsync(method, path, body, origin, rpId) });

    private async Task<JsonObject> AnswerAsync(HttpMethod method, string path, object? body, string origin, string rpId)
    {
        var bodySha256 = body is null ? null : Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(body))));
        var started = await JsonAsync(await SendAsync(HttpMethod.Post, Challenge, new { method = method.Method, path, bodySha256 }));
        return new JsonObject
        {
            ["challengeId"] = started.GetProperty("challengeId").GetString(),
            ["credential"] = _passkey.Assert(started.GetProperty("options").GetRawText(), origin, rpId),
        };
    }

    private static void WriteStatement(CborWriter writer, string? members, byte[] garbage)
    {
        if (members is null)
        {
            writer.WriteInt32(1);
            return;
        }

        var names = members.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        writer.WriteStartMap(names.Length);
        foreach (var name in names)
        {
            writer.WriteTextString(name);
            switch (name)
            {
                case "alg":
                    writer.WriteInt32(-7);
                    break;
                case "ver":
                    writer.WriteTextString("2.0");
                    break;
                case "x5c":
                    writer.WriteStartArray(1);
                    writer.WriteByteString(garbage);
                    writer.WriteEndArray();
                    break;
                default:
                    writer.WriteByteString(garbage);
                    break;
            }
        }

        writer.WriteEndMap();
    }

    private Task<HttpResponseMessage> SignInWithRecoveryCodeAsync() =>
        _host.PostAsync("/api/session/login", new { password = AuthTestHost.Password, recoveryCode = _recoveryCodes[0] });

    private async Task SignInAgainAsync()
    {
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        var answer = await _host.PostAsync("/api/session/login", new { password = AuthTestHost.Password, code = Code() });
        await ShouldBeAsync(answer, HttpStatusCode.NoContent);
        _cookie = AuthTestHost.SessionCookie(answer);
    }

    private string Code() => Totp.Code(_secret, Totp.StepAt(_time.GetUtcNow().UtcDateTime));

    // A code works once, so every proof waits for the next one.
    private string NextPassword()
    {
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        return Password(Code());
    }

    private static string Password(string? code) => Header(new JsonObject { ["password"] = AuthTestHost.Password, ["code"] = code });

    private static string Header(JsonObject proof) =>
        OwnProofTexts.Scheme + " " + Base64Url.EncodeToString(Encoding.UTF8.GetBytes(proof.ToJsonString()));

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body = null, string? proof = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("Sec-Fetch-Site", "same-origin");
        request.Headers.Add(HeaderNames.Cookie, _cookie);
        if (proof is not null)
        {
            request.Headers.TryAddWithoutValidation(HeaderNames.Authorization, proof);
        }

        if (body is not null)
        {
            request.Content = new ByteArrayContent(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(body)));
            request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
        }

        return _host.Client.SendAsync(request);
    }

    private void ShouldBeTold(params OwnerSecurityNoticeKind[] kinds)
    {
        _notices.Told.Select(told => told.Kind).ShouldBe(kinds);
        _notices.Told.ShouldAllBe(told => told.Name == "Laptop");
    }

    private static string Route(RouteEndpoint endpoint) => endpoint.RoutePattern.RawText!.TrimStart('/');

    private static async Task ShouldBeAsync(HttpResponseMessage answer, HttpStatusCode status) =>
        answer.StatusCode.ShouldBe(status, await answer.Content.ReadAsStringAsync());

    private static async Task ShouldRefuseAsync(HttpResponseMessage answer)
    {
        await ShouldBeAsync(answer, HttpStatusCode.UnprocessableEntity);
        (await answer.Content.ReadAsStringAsync()).ShouldContain(OwnProofTexts.PasskeyRefusedTitle);
        answer.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([OwnProofTexts.HeaderValue]);
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage answer)
    {
        var text = await answer.Content.ReadAsStringAsync();
        answer.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private Task<string> StateAsync() => UseAsync(context => context.Database.SqlQueryRaw<string>(
        "SELECT password_hash || protected_totp_secret || credential_version || (SELECT count(*) FROM owner_passkey) "
        + "|| (SELECT string_agg(code_hash, ',' ORDER BY code_hash) FROM owner_recovery_code) AS \"Value\" FROM owner_account").SingleAsync());

    private Task<int> CountAsync(string from) =>
        UseAsync(context => context.Database.SqlQueryRaw<int>($"SELECT count(*)::int AS \"Value\" FROM {from}").SingleAsync());

    private Task<int> SqlAsync(string sql) => UseAsync(context => context.Database.ExecuteSqlRawAsync(sql));

    private async Task<TResult> UseAsync<TResult>(Func<DbContext, Task<TResult>> use)
    {
        await using var scope = _host.App.Services.CreateAsyncScope();
        return await use(scope.ServiceProvider.GetRequiredService<PasskeyTestDbContext>());
    }
}
