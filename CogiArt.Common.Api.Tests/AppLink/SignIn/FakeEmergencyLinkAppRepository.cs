// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Emergency;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>An app that never had an emergency link.</summary>
internal sealed class FakeEmergencyLinkAppRepository : IEmergencyLinkAppRepository
{
    public Task<bool> IsReadyAsync(CancellationToken cancellationToken) => Task.FromResult(true);

    public Task AddAsync(EmergencyLink link) => Task.CompletedTask;

    public Task<int> RevokeAllAsync(DateTime nowUtc) => Task.FromResult(0);

    public Task<List<EmergencyLink>> ListUnseenAsync(CancellationToken cancellationToken) => Task.FromResult<List<EmergencyLink>>([]);

    public Task<bool> MarkSeenAsync(Guid id, DateTime seenUtc) => Task.FromResult(false);

    public Task TidyAsync(DateTime nowUtc) => Task.CompletedTask;

    public Task<bool> ClaimAsync(string valueHash, Guid sessionId, DateTime nowUtc) => Task.FromResult(false);

    public Task ReleaseAsync(Guid sessionId, DateTime nowUtc) => Task.CompletedTask;

    public Task<bool?> HoldsAsync(Guid sessionId, DateTime nowUtc, CancellationToken cancellationToken) => Task.FromResult<bool?>(null);

    public Task EndOthersAsync(Guid sessionId, DateTime nowUtc) => Task.CompletedTask;

    public Task EndSessionAsync(Guid sessionId, DateTime nowUtc) => Task.CompletedTask;

    public Task EndCreatedUntilAsync(DateTime createdUntilUtc, DateTime nowUtc) => Task.CompletedTask;
}
