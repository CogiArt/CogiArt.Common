// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The sweep deletes sign-in log rows older than 180 days, sessions that ended more than 30 days ago and stale brake rows, and keeps
/// everything younger and every running lock.
/// </summary>
[TestFixture]
[NonParallelizable]
public class AuthSweepServiceTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task One_run_deletes_what_is_past_its_retention_and_keeps_the_rest()
    {
        var now = Start.UtcDateTime;
        await using (var context = TestDatabase.CreateAuthContext())
        {
            context.Add(new OwnerAccount { Id = 1, PasswordHash = "hash", CreatedUtc = now, PasswordChangedUtc = now });
            context.Add(Event(now.AddDays(-181)));
            context.Add(Event(now.AddDays(-179)));
            context.Add(Session(now.AddDays(-40), revokedUtc: now.AddDays(-31)));
            context.Add(Session(now.AddDays(-2), revokedUtc: null));
            context.Add(new AuthThrottleEntry { Key = "pw:ip:203.0.113.1", WindowStartUtc = now.AddHours(-1), Failures = 1 });
            context.Add(new AuthThrottleEntry { Key = "pw:global", WindowStartUtc = now.AddHours(-30), LockedUntilUtc = now.AddHours(1), LockLevel = 1 });
            await context.SaveChangesAsync();
        }

        var services = new ServiceCollection();
        services.AddScoped(_ => TestDatabase.CreateAuthContext());
        services.AddScoped<ISignInEventRepository, SignInEventRepository<AuthTestDbContext>>();
        services.AddScoped<IOwnerSessionRepository, OwnerSessionRepository<AuthTestDbContext>>();
        services.AddScoped<IAuthThrottleRepository, AuthThrottleRepository<AuthTestDbContext>>();
        await using var provider = services.BuildServiceProvider();
        var sweep = new AuthSweepService(
            provider.GetRequiredService<IServiceScopeFactory>(), new NoSetupCodeGate(), new ManualTimeProvider(Start), NullLogger<AuthSweepService>.Instance);

        var result = await sweep.RunOnceAsync(CancellationToken.None);

        result.ShouldBe(new AuthSweepResult(1, 1, 1));
        await using var after = TestDatabase.CreateAuthContext();
        (await after.Set<SignInEvent>().CountAsync()).ShouldBe(1);
        (await after.Set<OwnerSession>().CountAsync()).ShouldBe(1);
        (await after.Set<AuthThrottleEntry>().Select(entry => entry.Key).ToListAsync()).ShouldBe(["pw:global"]);
    }

    private static SignInEvent Event(DateTime occurredUtc) =>
        new() { Id = Guid.NewGuid(), OccurredUtc = occurredUtc, Kind = SignInEventKind.SignIn, Outcome = SignInEventOutcome.Succeeded };

    private static OwnerSession Session(DateTime createdUtc, DateTime? revokedUtc) => new()
    {
        Id = Guid.NewGuid(), OwnerId = 1, TokenHash = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"), CreatedUtc = createdUtc,
        LastSeenUtc = createdUtc, AuthenticatedUtc = createdUtc, IdleExpiresUtc = createdUtc.AddHours(48),
        AbsoluteExpiresUtc = createdUtc.AddDays(7), RevokedUtc = revokedUtc,
    };
}