// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Net;
using System.Text.Json;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// What runs at the same moment as a change of the owner's sign-in. The test holds the lock of the owner row until the requests wait for
/// it in the database, so the order is the same in every run.
/// </summary>
[TestFixture]
[NonParallelizable]
[Category("Integration")]
public sealed class OwnerCredentialVersionTests
{
    private const string NewPassword = "another horse battery";
    private const long SmallestPlausibleStart = 1000;
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(20);

    private ManualTimeProvider _time = null!;
    private AuthTestHost _host = null!;
    private string _cookie = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(DateTimeOffset.UtcNow);
        _host = await AuthTestHost.StartAsync(auth => auth.TotpIssuer = "Test App", _time);
        _cookie = await _host.SetUpOwnerAsync();
    }

    [TearDown]
    public ValueTask TearDown() => _host.DisposeAsync();

    [Test]
    public async Task A_password_change_under_way_ends_with_signing_out_everywhere()
    {
        using var changed = await SignedOutEverywhereDuringAsync(ChangePasswordAsync);

        changed.IsSuccessStatusCode.ShouldBeFalse();
        await _host.SignInAsync();
    }

    [Test]
    public async Task Setting_up_the_authenticator_under_way_ends_with_signing_out_everywhere()
    {
        var secret = await StartEnrolmentAsync();

        using var confirmed = await SignedOutEverywhereDuringAsync(() => PostAsync(AuthRoutes.Totp, new { code = Code(secret) }));

        confirmed.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await OwnerAsync()).HasTotp.ShouldBeFalse();
    }

    [Test]
    public async Task Removing_the_authenticator_under_way_ends_with_signing_out_everywhere()
    {
        var secret = await EnrolAsync();

        using var removed = await SignedOutEverywhereDuringAsync(() => PostAsync(AuthRoutes.TotpDisable, new { code = Code(secret) }));

        removed.IsSuccessStatusCode.ShouldBeFalse();
        (await OwnerAsync()).HasTotp.ShouldBeTrue();
    }

    [Test]
    public async Task New_recovery_codes_under_way_end_with_signing_out_everywhere()
    {
        var secret = await EnrolAsync();
        var before = await RecoveryCodesAsync();

        using var renewed = await SignedOutEverywhereDuringAsync(() => PostAsync(AuthRoutes.RecoveryCodes, new { currentCode = Code(secret) }));

        renewed.IsSuccessStatusCode.ShouldBeFalse();
        (await RecoveryCodesAsync()).ShouldBe(before, ignoreOrder: true);
    }

    [Test]
    public async Task A_sign_in_under_way_ends_with_signing_out_everywhere()
    {
        using var signedIn = await SignedOutEverywhereDuringAsync(
            () => _host.PostAsync("/" + AuthRoutes.Login, new { password = AuthTestHost.Password }));

        signedIn.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await using (var context = TestDatabase.CreateAuthContext())
        {
            (await context.Set<OwnerSession>().CountAsync(session => session.RevokedUtc == null)).ShouldBe(0);
        }

        await _host.SignInAsync();
    }

    [Test]
    public async Task An_authenticator_is_not_set_up_beside_a_password_change_of_the_same_session()
    {
        var secret = await StartEnrolmentAsync();
        await using var context = TestDatabase.CreateAuthContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        await LockOwnerAsync(context);

        var changing = ChangePasswordAsync();
        await WaitForWaitersAsync(1);
        var confirming = PostAsync(AuthRoutes.Totp, new { code = Code(secret) });
        await WaitForWaitersAsync(2);
        await transaction.RollbackAsync();

        using var changed = await changing;
        using var confirmed = await confirming;
        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        confirmed.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await OwnerAsync()).HasTotp.ShouldBeFalse();
    }

    [Test]
    public async Task Every_change_of_the_sign_in_raises_the_number_and_the_session_that_makes_it_stays()
    {
        var number = await NumberAsync();
        number.ShouldBeGreaterThan(SmallestPlausibleStart);

        using (var changed = await ChangePasswordAsync())
        {
            changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        (await NumberAsync()).ShouldBe(++number);
        var secret = await EnrolAsync();
        (await NumberAsync()).ShouldBe(++number);

        NextCode();
        using (var renewed = await PostAsync(AuthRoutes.RecoveryCodes, new { currentCode = Code(secret) }))
        {
            renewed.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        (await NumberAsync()).ShouldBe(++number);
        NextCode();
        using (var removed = await PostAsync(AuthRoutes.TotpDisable, new { code = Code(secret) }))
        {
            removed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        (await NumberAsync()).ShouldBe(++number);
        await using var context = TestDatabase.CreateAuthContext();
        await new OwnerSessionRepository<AuthTestDbContext>(context).RevokeOthersAsync(null, Now());
        (await NumberAsync()).ShouldBe(++number);
    }

    [Test]
    public async Task A_new_owner_row_starts_with_a_number_of_its_own()
    {
        var first = await NumberAsync();
        await using var context = TestDatabase.CreateAuthContext();
        await context.Set<OwnerAccount>().ExecuteDeleteAsync();

        await _host.SetUpOwnerAsync();

        (await NumberAsync()).ShouldNotBe(first);
    }

    /// <summary>The request has passed the sign-in check and waits to write when the owner signs out everywhere.</summary>
    private async Task<HttpResponseMessage> SignedOutEverywhereDuringAsync(Func<Task<HttpResponseMessage>> request)
    {
        await using var context = TestDatabase.CreateAuthContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        await LockOwnerAsync(context);
        var running = request();
        await WaitForWaitersAsync(1);
        await new OwnerSessionRepository<AuthTestDbContext>(context).RevokeOthersAsync(null, Now());
        await transaction.CommitAsync();
        return await running;
    }

    private static Task LockOwnerAsync(DbContext context) =>
        context.Database.SqlQueryRaw<string>(AuthTables.OwnerRowLockSql, 1).ToListAsync();

    private static async Task WaitForWaitersAsync(int count)
    {
        await using var context = TestDatabase.CreateAuthContext();
        var watch = Stopwatch.StartNew();
        while (await context.Database.SqlQueryRaw<int>(
                   "SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'")
                   .SingleAsync() < count)
        {
            watch.Elapsed.ShouldBeLessThan(WaitLimit, "No request waits for the owner row.");
            await Task.Delay(20);
        }
    }

    private Task<HttpResponseMessage> ChangePasswordAsync() =>
        PostAsync(AuthRoutes.Password, new { currentPassword = AuthTestHost.Password, newPassword = NewPassword });

    private Task<HttpResponseMessage> PostAsync(string route, object body) => _host.PostAsync("/" + route.TrimStart('/'), body, _cookie);

    private async Task<string> StartEnrolmentAsync()
    {
        using var response = await PostAsync(AuthRoutes.TotpEnrolment, new { });
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("secret").GetString()!;
    }

    private async Task<string> EnrolAsync()
    {
        var secret = await StartEnrolmentAsync();
        using var confirmed = await PostAsync(AuthRoutes.Totp, new { code = Code(secret) });
        confirmed.StatusCode.ShouldBe(HttpStatusCode.OK);
        NextCode();
        return secret;
    }

    // A code works once.
    private void NextCode() => _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));

    private string Code(string secret)
    {
        Base32.TryDecode(secret, out var bytes).ShouldBeTrue();
        return Totp.Code(bytes, Totp.StepAt(Now()));
    }

    private DateTime Now() => _time.GetUtcNow().UtcDateTime;

    private static async Task<OwnerAccount> OwnerAsync()
    {
        await using var context = TestDatabase.CreateAuthContext();
        return await context.Set<OwnerAccount>().AsNoTracking().SingleAsync();
    }

    private static async Task<List<Guid>> RecoveryCodesAsync()
    {
        await using var context = TestDatabase.CreateAuthContext();
        return await context.Set<OwnerRecoveryCode>().Select(code => code.Id).ToListAsync();
    }

    private static async Task<long> NumberAsync()
    {
        await using var context = TestDatabase.CreateAuthContext();
        return await context.Database.SqlQueryRaw<long>("SELECT credential_version AS \"Value\" FROM owner_account").SingleAsync();
    }
}
