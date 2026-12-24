// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>
/// Counts the owner's "that was not me" per link, in memory: <see cref="SignInLimits.RefusalsUntilPause"/> within
/// <see cref="SignInLimits.RefusalWindow"/> pause the proofs of that link for <see cref="SignInLimits.RefusalPause"/>. Other links go on.
/// </summary>
public sealed class SignInRefusalPause
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, List<DateTime>> _refusals = [];
    private readonly Dictionary<Guid, DateTime> _pausedSince = [];

    public bool IsPaused(Guid linkId, DateTime nowUtc)
    {
        lock (_gate)
        {
            return IsPausedNow(linkId, nowUtc);
        }
    }

    /// <summary>Counts one refusal; in a pause nothing is counted, so refusing never makes it longer.</summary>
    public void Count(Guid linkId, DateTime nowUtc)
    {
        lock (_gate)
        {
            if (IsPausedNow(linkId, nowUtc))
            {
                return;
            }

            var refusals = _refusals.GetValueOrDefault(linkId) ?? [];
            refusals.RemoveAll(refused => !SignInLimits.IsWithin(refused, nowUtc, SignInLimits.RefusalWindow));
            refusals.Add(nowUtc);
            if (refusals.Count < SignInLimits.RefusalsUntilPause)
            {
                _refusals[linkId] = refusals;
                return;
            }

            _refusals.Remove(linkId);
            _pausedSince[linkId] = nowUtc;
        }
    }

    private bool IsPausedNow(Guid linkId, DateTime nowUtc) =>
        _pausedSince.TryGetValue(linkId, out var since) && SignInLimits.IsWithin(since, nowUtc, SignInLimits.RefusalPause);
}
