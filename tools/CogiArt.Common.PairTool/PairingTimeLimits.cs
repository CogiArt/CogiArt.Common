// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.PairTool;

/// <summary>How long each program may take before it is stopped.</summary>
internal sealed record PairingTimeLimits(TimeSpan Offer, TimeSpan Link, TimeSpan Withdraw)
{
    private static readonly TimeSpan ShortCommand = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan LongCommand = TimeSpan.FromMinutes(3);

    // The app asks the house several times, each with a limit of its own.
    internal static readonly PairingTimeLimits Default = new(ShortCommand, LongCommand, ShortCommand);
}
