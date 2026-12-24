// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth;

/// <summary>Marks a route that needs the owner's proof at the house while the owner signs in there (<see cref="KcFreshSignIn.ProvenAtHouse{TBuilder}"/>).</summary>
public sealed class KcProvenAtHouseMetadata
{
    public static KcProvenAtHouseMetadata Instance { get; } = new();

    private KcProvenAtHouseMetadata()
    {
    }
}
