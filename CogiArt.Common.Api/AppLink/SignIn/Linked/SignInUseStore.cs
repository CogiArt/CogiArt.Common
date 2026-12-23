// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// The derived sessions really used since the last question to the source, in memory. A question is due only once a minute, so the
/// request that asks need not be the one that was a use.
/// </summary>
public sealed class SignInUseStore
{
    private readonly ConcurrentDictionary<Guid, bool> _used = new();

    public void Mark(Guid sessionId) => _used[sessionId] = true;

    /// <returns>True when the session was used since the last call</returns>
    public bool Take(Guid sessionId) => _used.TryRemove(sessionId, out _);
}
