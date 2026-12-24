// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth;

/// <summary>Marks a route that is refused in a session of an owner who signs in at the house.</summary>
public sealed class KcRefusedAtHouseMetadata
{
    public static KcRefusedAtHouseMetadata Instance { get; } = new();

    private KcRefusedAtHouseMetadata()
    {
    }
}
