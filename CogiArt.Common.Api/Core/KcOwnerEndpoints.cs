// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using Microsoft.AspNetCore.Builder;

namespace CogiArt.Common.Api.Core;

/// <summary>
/// Wraps the configure callback of an area so every endpoint it maps carries <see cref="KcOwnerEndpointMetadata"/> and the recovery gate
/// (<see cref="KcRecoveryRestriction"/>: a session opened with a recovery code is refused unless the route is allowed) before the app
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
            builder.RequireUnrestrictedOwnerSession();
            configure(builder, kind);
        };
}