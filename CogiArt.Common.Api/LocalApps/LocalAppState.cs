// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.LocalApps;

/// <summary>The content of a state file. It holds no secret.</summary>
internal sealed record LocalAppState
{
    internal const int CurrentVersion = 1;

    public required int Version { get; init; }

    public required string App { get; init; }

    public required string Address { get; init; }

    public required bool HasOwner { get; init; }
}
