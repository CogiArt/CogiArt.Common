// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// The retention cleanup: tokens revoked or expired more than the retention days ago are deleted, younger ended tokens and active
/// tokens stay; the hosted service runs once at the start and again after its interval; a failing run never stops the host.
/// </summary>
[TestFixture]
[NonParallelizable]
public class McpTokenCleanupTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private WebApplication? _app;
    private ManualTimeProvider _time = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(Start);
    }

    [TearDown]
    public async Task TearDown()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    [Test]
    public async Task Tokens_ended_longer_ago_than_the_retention_are_deleted_the_others_stay()
    {
        await SeedAsync();
        _app = await McpTestHost.StartAsync(_ => { }, time: _time, replace: services => services.RemoveAll<Microsoft.Extensions.Hosting.IHostedService>());

        var deleted = await _app.Services.GetRequiredService<McpTokenCleanupService>().RunOnceAsync(CancellationToken.None);

        deleted.ShouldBe(2);
        (await LabelsAsync()).ShouldBe(["active", "expired-recently", "revoked-recently"], ignoreOrder: true);
    }

    [Test]
    public async Task The_service_cleans_again_after_its_interval()
    {
        _app = await McpTestHost.StartAsync(_ => { }, time: _time);
        await SeedAsync();

        _time.Advance(McpTokenCleanupService.Interval);

        await WaitUntilAsync(async () => !(await LabelsAsync()).Contains("revoked-long-ago"));
        (await LabelsAsync()).ShouldNotContain("expired-long-ago");
    }

    [Test]
    public async Task The_retention_option_is_honoured()
    {
        await SeedAsync();
        _app = await McpTestHost.StartAsync(_ => { }, options => options.TokenRetentionDays = 60, time: _time,
            replace: services => services.RemoveAll<Microsoft.Extensions.Hosting.IHostedService>());

        (await _app.Services.GetRequiredService<McpTokenCleanupService>().RunOnceAsync(CancellationToken.None)).ShouldBe(0);
    }

    [Test]
    public async Task A_failing_run_is_logged_by_its_type_and_does_not_stop_the_host()
    {
        var logs = new LogCapture();
        _app = await McpTestHost.StartAsync(_ => { }, logs: logs, time: _time,
            replace: services => services.AddScoped<IMcpTokenRepository, FailingCleanupRepository>());

        await WaitUntilAsync(() => Task.FromResult(logs.Messages.Any(message => message.Contains(nameof(TimeoutException), StringComparison.Ordinal))));
        logs.AllText.ShouldNotContain(text => text.Contains(FailingCleanupRepository.SecretText, StringComparison.Ordinal));
        _app.Services.GetRequiredService<Microsoft.Extensions.Hosting.IHostApplicationLifetime>().ApplicationStopping.IsCancellationRequested.ShouldBeFalse();
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(50);
        }

        (await condition()).ShouldBeTrue();
    }

    private static async Task<List<string>> LabelsAsync()
    {
        await using var context = TestDatabase.CreateMcpContext();
        return await context.Set<McpAccessToken>().AsNoTracking().Select(token => token.Label).ToListAsync();
    }

    private static async Task SeedAsync()
    {
        var now = Start.UtcDateTime;
        await using var context = TestDatabase.CreateMcpContext();
        context.Set<McpAccessToken>().AddRange(
            Token("active", now.AddDays(-10), now.AddDays(80), null),
            Token("revoked-recently", now.AddDays(-40), now.AddDays(50), now.AddDays(-29)),
            Token("revoked-long-ago", now.AddDays(-40), now.AddDays(50), now.AddDays(-31)),
            Token("expired-recently", now.AddDays(-110), now.AddDays(-20), null),
            Token("expired-long-ago", now.AddDays(-130), now.AddDays(-40), null));
        await context.SaveChangesAsync();
    }

    private sealed class FailingCleanupRepository(McpOnlyTestDbContext context) : IMcpTokenRepository
    {
        internal const string SecretText = "cleanup-secret-4711";
        private readonly McpTokenRepository<McpOnlyTestDbContext> _inner = new(context);

        public Task<bool> AddWithinLimitAsync(McpAccessToken token, int maxActive, DateTime nowUtc, CancellationToken cancellationToken) =>
            _inner.AddWithinLimitAsync(token, maxActive, nowUtc, cancellationToken);

        public Task<McpAccessToken?> FindActiveByHashAsync(string tokenHash, DateTime nowUtc, CancellationToken cancellationToken) =>
            _inner.FindActiveByHashAsync(tokenHash, nowUtc, cancellationToken);

        public Task<McpAccessToken?> FindIssuedForAsync(string issuedFor, CancellationToken cancellationToken) =>
            _inner.FindIssuedForAsync(issuedFor, cancellationToken);

        public Task<McpAppTokenIssue> IssueForAppAsync(
            McpAccessToken token, bool again, int maxActive, DateTime nowUtc, CancellationToken cancellationToken) =>
            _inner.IssueForAppAsync(token, again, maxActive, nowUtc, cancellationToken);

        public Task DenyAppAsync(McpAccessToken revoked, CancellationToken cancellationToken) => _inner.DenyAppAsync(revoked, cancellationToken);

        public Task<bool> KnowsAppTokensAsync(CancellationToken cancellationToken) => _inner.KnowsAppTokensAsync(cancellationToken);

        public Task<int> RevokeAllIssuedAsync(IReadOnlyList<McpAccessToken> revoked, DateTime revokedUtc, CancellationToken cancellationToken) =>
            _inner.RevokeAllIssuedAsync(revoked, revokedUtc, cancellationToken);

        public Task<bool> OfferRenewalAsync(
            Guid id, string issuedFor, string? scope, string renewalHash, string renewalSuffix, DateTime renewalExpiresUtc, DateTime nowUtc,
            CancellationToken cancellationToken) =>
            _inner.OfferRenewalAsync(id, issuedFor, scope, renewalHash, renewalSuffix, renewalExpiresUtc, nowUtc, cancellationToken);

        public Task<bool> TakeOverRenewalAsync(Guid id, string renewalHash, DateTime nowUtc, CancellationToken cancellationToken) =>
            _inner.TakeOverRenewalAsync(id, renewalHash, nowUtc, cancellationToken);

        public Task<bool> IsActiveAsync(Guid id, DateTime nowUtc, CancellationToken cancellationToken) =>
            _inner.IsActiveAsync(id, nowUtc, cancellationToken);

        public Task TouchLastUsedAsync(Guid id, DateTime usedUtc, DateTime touchedBeforeUtc, CancellationToken cancellationToken) =>
            _inner.TouchLastUsedAsync(id, usedUtc, touchedBeforeUtc, cancellationToken);

        public Task<IReadOnlyList<McpAccessToken>> ListAsync(
            System.Linq.Expressions.Expression<Func<McpAccessToken, bool>> visible, int limit, CancellationToken cancellationToken) =>
            _inner.ListAsync(visible, limit, cancellationToken);

        public Task<bool> RevokeAsync(
            Guid id, System.Linq.Expressions.Expression<Func<McpAccessToken, bool>> visible, DateTime revokedUtc, CancellationToken cancellationToken) =>
            _inner.RevokeAsync(id, visible, revokedUtc, cancellationToken);

        public Task<int> RevokeAllForOwnerAsync(int ownerId, DateTime revokedUtc, CancellationToken cancellationToken) =>
            _inner.RevokeAllForOwnerAsync(ownerId, revokedUtc, cancellationToken);

        public Task<int> DeleteEndedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken) =>
            throw new TimeoutException(SecretText);
    }

    private static McpAccessToken Token(string label, DateTime created, DateTime expires, DateTime? revoked) => new()
    {
        Id = Guid.NewGuid(),
        OwnerId = 7,
        Label = label,
        TokenHash = McpTokenGenerator.Hash(label),
        DisplaySuffix = "abcd",
        CreatedUtc = created,
        ExpiresUtc = expires,
        RevokedUtc = revoked,
    };
}
