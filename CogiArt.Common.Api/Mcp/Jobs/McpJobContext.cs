// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Auth;

namespace CogiArt.Common.Api.Mcp.Jobs;

/// <summary>
/// What a running job gets: its id, the caller, its own service scope, and the check it must call right before it persists anything.
/// </summary>
public sealed class McpJobContext
{
    private readonly Func<CancellationToken, Task<bool>> _isTokenActive;

    internal McpJobContext(Guid jobId, McpCaller caller, IServiceProvider services, Func<CancellationToken, Task<bool>> isTokenActive)
    {
        JobId = jobId;
        Caller = caller;
        Services = services;
        _isTokenActive = isTokenActive;
    }

    public Guid JobId { get; }

    public McpCaller Caller { get; }

    /// <summary>The job's own scope (a fresh database context; the request's scope is gone once the call answered).</summary>
    public IServiceProvider Services { get; }

    /// <summary>
    /// True while the job's token is neither revoked nor expired, read from the database at this moment, and its owner is active
    /// (<see cref="Tokens.IMcpOwnerGate"/>). A job calls it right before it
    /// persists a result and persists nothing when it is false (a revocation may arrive between the last cancellation check and the write).
    /// </summary>
    public Task<bool> IsTokenActiveAsync(CancellationToken cancellationToken) => _isTokenActive(cancellationToken);
}
