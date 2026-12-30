// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.OwnerNotices;
using CogiArt.Common.Api.Tests.AppLink.SignIn;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The owner is told about a new password, authenticator, recovery codes and about an emergency link: stored with the change, one open
/// notice per kind whose name counts how often it happened.
/// </summary>
[TestFixture]
[NonParallelizable]
public class OwnerCredentialNoticeTests
{
    private const string NewPassword = "another correct horse battery";
    private static readonly DateTimeOffset Start = new(2026, 3, 1, 8, 0, 15, TimeSpan.Zero);
    private AuthTestHost? _host;
    private string? _setupFolder;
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

        if (_setupFolder is not null && Directory.Exists(_setupFolder))
        {
            Directory.Delete(_setupFolder, recursive: true);
        }
    }

    [Test]
    public async Task A_new_password_is_told_in_the_transaction_that_stores_it()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        (await OpenAsync()).ShouldBeEmpty();

        (await ChangePasswordAsync(host, cookie, AuthTestHost.Password, NewPassword)).ShouldBe(HttpStatusCode.NoContent);

        var notice = (await OpenAsync()).ShouldHaveSingleItem();
        notice.Kind.ShouldBe(OwnerSecurityNoticeKind.PasswordChanged);
        notice.Name.ShouldBe("1");
        (await TransactionOfAsync("owner_notice")).ShouldBe(await TransactionOfAsync("owner_account"));
    }

    [Test]
    public async Task A_repeated_change_renews_the_open_notice_and_counts()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        await ChangePasswordAsync(host, cookie, AuthTestHost.Password, NewPassword);
        var first = (await OpenAsync()).Single();
        _time.Advance(TimeSpan.FromMinutes(1));

        await ChangePasswordAsync(host, cookie, NewPassword, AuthTestHost.Password);
        await ChangePasswordAsync(host, cookie, AuthTestHost.Password, NewPassword);

        var notice = (await OpenAsync()).ShouldHaveSingleItem();
        notice.Name.ShouldBe("3");
        notice.Id.ShouldNotBe(first.Id, "marking the older one as seen must leave the newer one open");
        notice.OccurredUtc.ShouldBeGreaterThan(first.OccurredUtc);
    }

    [Test]
    public async Task A_seen_notice_is_counted_from_the_start_again()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        await ChangePasswordAsync(host, cookie, AuthTestHost.Password, NewPassword);
        await using (var context = TestDatabase.CreateAuthContext())
        {
            await context.Database.ExecuteSqlRawAsync("UPDATE owner_notice SET seen_utc = now()");
        }

        await ChangePasswordAsync(host, cookie, NewPassword, AuthTestHost.Password);

        (await OpenAsync()).ShouldHaveSingleItem().Name.ShouldBe("1");
    }

    [Test]
    public async Task A_refused_change_tells_nothing()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();

        (await ChangePasswordAsync(host, cookie, "not the password at all", NewPassword)).ShouldBe(HttpStatusCode.UnprocessableEntity);

        (await OpenAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task An_app_without_the_notices_of_the_library_changes_the_password_as_before()
    {
        var host = await AuthTestHost.StartAsync(time: _time);
        _host = host;
        var cookie = await host.SetUpOwnerAsync();

        (await ChangePasswordAsync(host, cookie, AuthTestHost.Password, NewPassword)).ShouldBe(HttpStatusCode.NoContent);

        (await OpenAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_new_and_a_removed_authenticator_and_new_recovery_codes_are_told()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        var secret = await EnrolAsync(host, cookie);
        var enrolled = (await OpenAsync()).ShouldHaveSingleItem();
        enrolled.Kind.ShouldBe(OwnerSecurityNoticeKind.AuthenticatorChanged);
        enrolled.Name.ShouldBe("1");
        (await TransactionOfAsync("owner_notice")).ShouldBe(await TransactionOfAsync("owner_account"));

        _time.Advance(TimeSpan.FromSeconds(30));
        (await host.PostAsync("/api/session/recovery-codes", new { currentCode = CodeNow(secret) }, cookie)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await OpenAsync()).Select(notice => notice.Kind).ShouldBe(
            [OwnerSecurityNoticeKind.AuthenticatorChanged, OwnerSecurityNoticeKind.RecoveryCodesRenewed], ignoreOrder: true);

        _time.Advance(TimeSpan.FromSeconds(30));
        (await host.PostAsync("/api/session/totp/disable", new { code = CodeNow(secret) }, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await OpenAsync()).Single(notice => notice.Kind == OwnerSecurityNoticeKind.AuthenticatorChanged).Name.ShouldBe("2");
    }

    [Test]
    public async Task The_authenticator_that_is_part_of_the_first_setup_is_not_told()
    {
        _setupFolder = Path.Combine(Path.GetTempPath(), "kc-notice-setup-" + Guid.NewGuid().ToString("N"));
        var file = Path.Combine(_setupFolder, "setup-code.txt");
        var host = _host = await AuthTestHost.StartAsync<OwnerNoticeAuthTestDbContext>(
            auth => auth.SetupCodeFile = file, _time,
            common: options =>
            {
                options.OwnerNotices.Enabled = true;
                options.Hosting.Mode = KcHostingMode.Server;
                options.Hosting.PublicOrigin = "https://app.example.org";
            },
            serverMode: true);
        var code = File.ReadAllText(file).Trim();
        var started = await host.PostAsync("/api/session/setup/authenticator", new { setupCode = code });
        var enrolment = JsonDocument.Parse(await started.Content.ReadAsStringAsync()).RootElement;

        var setup = await host.PostAsync("/api/session/setup", new
        {
            password = AuthTestHost.Password,
            setupCode = code,
            enrolmentId = enrolment.GetProperty("enrolmentId").GetString(),
            code = CodeNow(enrolment.GetProperty("secret").GetString()!),
        });

        setup.StatusCode.ShouldBe(HttpStatusCode.OK);
        await using var context = FullContext();
        (await context.Set<OwnerAccount>().SingleAsync()).TotpEnrolledUtc.ShouldNotBeNull();
        (await OpenAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task An_authenticator_switched_on_for_the_first_time_after_the_setup_is_told()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        (await OpenAsync()).ShouldBeEmpty();
        _time.Advance(TimeSpan.FromDays(1));
        cookie = await SignInAsync(host);

        await EnrolAsync(host, cookie);

        (await OpenAsync()).ShouldHaveSingleItem().Kind.ShouldBe(OwnerSecurityNoticeKind.AuthenticatorChanged);
    }

    [Test]
    public async Task An_emergency_link_is_told_when_it_is_created_and_when_it_is_used()
    {
        await using var context = FullContext();
        // Without the savepoints of SaveChanges the rows of one transaction carry one number.
        context.Database.AutoSavepointsEnabled = false;
        var links = new EmergencyLinkRepository<FullTestDbContext>(context);
        context.Add(new OwnerAccount
        {
            Id = SingleOwnerId.OwnerId, PasswordHash = string.Empty, SignInAtHouse = true,
            CreatedUtc = Start.UtcDateTime, PasswordChangedUtc = Start.UtcDateTime,
        });
        await context.SaveChangesAsync();

        await links.AddAsync(Link("first", Start.UtcDateTime));

        (await OpenAsync()).ShouldHaveSingleItem().Kind.ShouldBe(OwnerSecurityNoticeKind.EmergencyLinkCreated);
        (await TransactionOfAsync("owner_notice")).ShouldBe(await TransactionOfAsync("emergency_link"));

        (await links.UseAsync("unknown", Session(), atHouseBySetting: false)).ShouldBeFalse();
        (await OpenAsync()).ShouldHaveSingleItem();

        (await links.UseAsync("first", Session(), atHouseBySetting: false)).ShouldBeTrue();
        (await OpenAsync()).Select(notice => notice.Kind).ShouldBe(
            [OwnerSecurityNoticeKind.EmergencyLinkCreated, OwnerSecurityNoticeKind.EmergencyLinkUsed], ignoreOrder: true);
    }

    [Test]
    public async Task An_app_with_sessions_of_its_own_tells_its_emergency_links_too()
    {
        await using var context = FullContext();
        var links = new EmergencyLinkAppRepository<FullTestDbContext>(context, new FakeAppSessions());

        await links.AddAsync(Link("own", Start.UtcDateTime));
        (await links.ClaimAsync("unknown", Guid.NewGuid(), Start.UtcDateTime)).ShouldBeFalse();
        (await OpenAsync()).ShouldHaveSingleItem().Kind.ShouldBe(OwnerSecurityNoticeKind.EmergencyLinkCreated);

        (await links.ClaimAsync("own", Guid.NewGuid(), Start.UtcDateTime)).ShouldBeTrue();

        (await OpenAsync()).Select(notice => notice.Kind).ShouldBe(
            [OwnerSecurityNoticeKind.EmergencyLinkCreated, OwnerSecurityNoticeKind.EmergencyLinkUsed], ignoreOrder: true);
    }

    [Test]
    public async Task Every_told_change_of_the_access_has_a_row_of_its_own_in_the_sign_in_log()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        await ChangePasswordAsync(host, cookie, AuthTestHost.Password, NewPassword);
        cookie = await SignInAsync(host, NewPassword);
        var secret = await EnrolAsync(host, cookie);
        _time.Advance(TimeSpan.FromSeconds(30));
        (await host.PostAsync("/api/session/recovery-codes", new { currentCode = CodeNow(secret) }, cookie)).StatusCode.ShouldBe(HttpStatusCode.OK);
        _time.Advance(TimeSpan.FromSeconds(30));
        (await host.PostAsync("/api/session/totp/disable", new { code = CodeNow(secret) }, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using var context = FullContext();
        var kinds = await context.Set<SignInEvent>().Select(entry => entry.Kind).ToListAsync();
        new[]
        {
            SignInEventKind.PasswordChange, SignInEventKind.TotpEnabled, SignInEventKind.RecoveryCodesRenewed, SignInEventKind.TotpDisabled,
        }.ShouldAllBe(kind => kinds.Contains(kind));
    }

    private async Task<AuthTestHost> StartAsync() =>
        _host = await AuthTestHost.StartAsync<OwnerNoticeAuthTestDbContext>(time: _time, common: options => options.OwnerNotices.Enabled = true);

    private static async Task<string> SignInAsync(AuthTestHost host, string password = AuthTestHost.Password) =>
        AuthTestHost.SessionCookie(await host.PostAsync("/api/session/login", new { password }));

    private static async Task<HttpStatusCode> ChangePasswordAsync(AuthTestHost host, string cookie, string current, string next) =>
        (await host.PostAsync("/api/session/password", new { currentPassword = current, newPassword = next }, cookie)).StatusCode;

    private async Task<string> EnrolAsync(AuthTestHost host, string cookie)
    {
        var started = await host.PostAsync("/api/session/totp/enrolment", new { }, cookie);
        started.StatusCode.ShouldBe(HttpStatusCode.OK);
        var secret = JsonDocument.Parse(await started.Content.ReadAsStringAsync()).RootElement.GetProperty("secret").GetString()!;
        (await host.PostAsync("/api/session/totp", new { code = CodeNow(secret) }, cookie)).StatusCode.ShouldBe(HttpStatusCode.OK);
        return secret;
    }

    private string CodeNow(string secret) =>
        Totp.Code(Bytes(secret), Totp.StepAt(_time.GetUtcNow().UtcDateTime));

    private static byte[] Bytes(string secret)
    {
        Base32.TryDecode(secret, out var bytes).ShouldBeTrue();
        return bytes;
    }

    private static FullTestDbContext FullContext() => new(
        new DbContextOptionsBuilder<FullTestDbContext>().UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options);

    private static EmergencyLink Link(string hash, DateTime now) => new()
    {
        Id = Guid.NewGuid(), ValueHash = hash, CreatedUtc = now, ExpiresUtc = now + EmergencyLinkRules.LinkLifetime,
    };

    private static OwnerSession Session() => new()
    {
        Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, CreatedUtc = Start.UtcDateTime, AuthMethod = OwnerAuthMethod.EmergencyLink,
        TokenHash = SignInRandomValue.Hash(SignInRandomValue.Create()), LastSeenUtc = Start.UtcDateTime, AuthenticatedUtc = Start.UtcDateTime,
        IdleExpiresUtc = Start.UtcDateTime.AddHours(1), AbsoluteExpiresUtc = Start.UtcDateTime.AddHours(1),
    };

    private static async Task<List<OwnerNotice>> OpenAsync()
    {
        await using var context = FullContext();
        return await context.Set<OwnerNotice>().AsNoTracking().Where(notice => notice.SeenUtc == null).ToListAsync();
    }

    private static async Task<long> TransactionOfAsync(string table)
    {
        await using var context = FullContext();
        var sql = $"SELECT max(xmin::text::bigint) AS \"Value\" FROM {table}";
        return await context.Database.SqlQueryRaw<long>(sql).SingleAsync();
    }
}
