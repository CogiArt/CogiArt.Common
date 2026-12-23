// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// Lets the source be asked once for questions in quick succession: the bar, the text window and the panel of an app each ask on
/// their own.
/// </summary>
/// <param name="time">Measures the pause</param>
public sealed class AppLinkRefreshBrake(TimeProvider time)
{
    private readonly Lock _gate = new();
    private DateTimeOffset? _asked;

    /// <returns>True when the source is to be asked now; the pause starts with it</returns>
    public bool TryPass()
    {
        lock (_gate)
        {
            var now = time.GetUtcNow();
            if (_asked is { } asked && now - asked < TimeSpan.FromSeconds(AppLinkLimits.RefreshBrakeSeconds))
            {
                return false;
            }

            _asked = now;
            return true;
        }
    }
}
