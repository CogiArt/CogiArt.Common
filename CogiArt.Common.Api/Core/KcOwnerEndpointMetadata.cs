// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core;

/// <summary>
/// Marks an endpoint of the library that acts for the owner and whose protection the app attaches in the area's configure callback
/// (preferences, speech, LLM). With the Auth area on, the start check refuses (server mode) or warns about (local mode) a marked
/// endpoint without an authorization requirement.
/// </summary>
public sealed class KcOwnerEndpointMetadata
{
    public static readonly KcOwnerEndpointMetadata Instance = new();

    private KcOwnerEndpointMetadata()
    {
    }
}