// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;

namespace CogiArt.Common.Api.Core;

/// <summary>
/// Pins an endpoint to one authentication scheme: the policy names only that scheme and requires an authenticated principal, so the
/// endpoint signs in by that scheme alone, whatever the app's default scheme is (an app that adds a second scheme, for example the MCP
/// token scheme, cannot open its owner endpoints with it by accident). The endpoint's authorize entry names the scheme too (without it the
/// framework adds a bare <c>[Authorize]</c>, which an app's scheme-pin guard rejects). Needs the app's <c>AddAuthorization</c>.
/// </summary>
public static class KcEndpointAuthorization
{
    public const string MissingSchemeMessage = "An endpoint can only be pinned to a named authentication scheme.";

    /// <param name="builder">The endpoint (or group) to pin</param>
    /// <param name="scheme">The authentication scheme the endpoint accepts</param>
    public static TBuilder RequireScheme<TBuilder>(this TBuilder builder, string scheme)
        where TBuilder : IEndpointConventionBuilder
    {
        if (string.IsNullOrWhiteSpace(scheme))
        {
            throw new ArgumentException(MissingSchemeMessage, nameof(scheme));
        }

        return builder
            .WithMetadata(new AuthorizeAttribute { AuthenticationSchemes = scheme })
            .RequireAuthorization(new AuthorizationPolicyBuilder(scheme).RequireAuthenticatedUser().Build());
    }
}
