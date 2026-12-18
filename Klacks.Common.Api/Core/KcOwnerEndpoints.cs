// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Builder;

namespace Klacks.Common.Api.Core;

/// <summary>
/// Wraps the configure callback of an area so every endpoint it maps carries <see cref="KcOwnerEndpointMetadata"/> before the app
/// attaches its policy.
/// </summary>
public static class KcOwnerEndpoints
{
    /// <param name="configure">The app's callback of the area</param>
    public static Action<TBuilder, KcEndpointKind> Marked<TBuilder>(Action<TBuilder, KcEndpointKind> configure)
        where TBuilder : IEndpointConventionBuilder =>
        (builder, kind) =>
        {
            builder.WithMetadata(KcOwnerEndpointMetadata.Instance);
            configure(builder, kind);
        };
}