// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The owner reset ends every way in at once: the owner row (with the authenticator, the recovery codes and the sessions), every lock of
/// the brake and, when the app has the MCP table, every MCP token; it writes one reset row to the sign-in log and keeps the rest of the log.
/// </summary>
[TestFixture]
[NonParallelizable]
public class OwnerResetTests
{
    private static readonly DateTime Now = new(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_reset_removes_every_way_in_and_logs_one_row()
    {
        await using (var context = TestDatabase.CreateAuthContext())
        {
            context.Add(new OwnerAccount { Id = 1, PasswordHash = "hash", CreatedUtc = Now, PasswordChangedUtc = Now, ProtectedTotpSecret = "x", TotpEnrolledUtc = Now });
            context.Add(new OwnerRecoveryCode { Id = Guid.NewGuid(), OwnerId = 1, CodeHash = "code-hash", CreatedUtc = Now });
            context.Add(new OwnerSession
            {
                Id = Guid.NewGuid(), OwnerId = 1, TokenHash = new string('a', 64), CreatedUtc = Now, LastSeenUtc = Now, AuthenticatedUtc = Now,
                IdleExpiresUtc = Now.AddHours(48), AbsoluteExpiresUtc = Now.AddDays(7),
            });
            context.Add(new AuthThrottleEntry { Key = "pw:global", WindowStartUtc = Now, LockedUntilUtc = Now.AddHours(1), LockLevel = 1 });
            context.Add(new McpAccessToken
            {
                Id = Guid.NewGuid(), OwnerId = 1, Label = "tool", TokenHash = new string('b', 64), DisplaySuffix = "abcd", CreatedUtc = Now,
                ExpiresUtc = Now.AddDays(90),
            });
            context.Add(new McpAccessToken
            {
                Id = Guid.NewGuid(), OwnerId = 1, Label = "partner", TokenHash = new string('c', 64), DisplaySuffix = "efgh", CreatedUtc = Now,
                ExpiresUtc = Now.AddDays(90), IssuedFor = "partner", RenewalHash = new string('d', 64), RenewalSetUtc = Now,
            });
            context.Add(new SignInEvent { Id = Guid.NewGuid(), OccurredUtc = Now.AddDays(-1), Kind = SignInEventKind.SignIn, Outcome = SignInEventOutcome.Succeeded });
            await context.SaveChangesAsync();
        }

        await using (var context = TestDatabase.CreateAuthContext())
        {
            (await new OwnerReset<AuthTestDbContext>(context).ResetAsync(Now)).ShouldBeTrue();
        }

        await using var after = TestDatabase.CreateAuthContext();
        (await after.Set<OwnerAccount>().CountAsync()).ShouldBe(0);
        (await after.Set<OwnerRecoveryCode>().CountAsync()).ShouldBe(0);
        (await after.Set<OwnerSession>().CountAsync()).ShouldBe(0);
        (await after.Set<AuthThrottleEntry>().CountAsync()).ShouldBe(0);
        var kept = (await after.Set<McpAccessToken>().ToListAsync()).ShouldHaveSingleItem();
        kept.IssuedFor.ShouldBe("partner");
        kept.RevokedUtc.ShouldBe(Now);
        kept.RenewalHash.ShouldBeNull();
        var events = await after.Set<SignInEvent>().OrderBy(entry => entry.OccurredUtc).ToListAsync();
        events.Count.ShouldBe(2);
        events[1].Kind.ShouldBe(SignInEventKind.SignInReset);
        events[1].OccurredUtc.ShouldBe(Now);
    }

    [Test]
    public async Task A_reset_without_an_owner_says_so_and_still_lifts_the_locks()
    {
        await using (var context = TestDatabase.CreateAuthContext())
        {
            context.Add(new AuthThrottleEntry { Key = "pw:ip:203.0.113.1", WindowStartUtc = Now, LockedUntilUtc = Now.AddHours(1), LockLevel = 1 });
            await context.SaveChangesAsync();
        }

        await using var reset = TestDatabase.CreateAuthContext();
        (await new OwnerReset<AuthTestDbContext>(reset).ResetAsync(Now)).ShouldBeFalse();
        (await reset.Set<AuthThrottleEntry>().CountAsync()).ShouldBe(0);
    }
}