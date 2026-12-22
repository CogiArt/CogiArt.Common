// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>Marks the route the link token signs in on.</summary>
public sealed class AppLinkEndpointMetadata
{
    public static readonly AppLinkEndpointMetadata Instance = new();

    private AppLinkEndpointMetadata()
    {
    }
}
