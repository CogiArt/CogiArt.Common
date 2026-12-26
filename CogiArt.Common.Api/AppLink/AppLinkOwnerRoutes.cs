// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// The rules of the owner's link routes on both sides: a registered owner scheme, a fresh sign-in for the sensitive routes, and no
/// anonymous access whatever the app's callback attaches. Anything missing stops the start.
/// </summary>
internal static class AppLinkOwnerRoutes
{
    internal const string OwnerSchemeMessage =
        "The owner's link routes must be pinned to the app's own registered sign-in scheme, never to the link token scheme.";

    internal const string FreshSignInMessage =
        "The link routes need a fresh sign-in: the library's Auth area with its scheme as owner scheme, or a registered policy of the "
        + "app that names no other scheme. With Auth.OwnProofPerAction only the library's Auth area will do.";

    internal static void Require(
        IEndpointRouteBuilder endpoints, CogiArtCommonOptions options, string ownerScheme, KcAppLinkFreshSignIn freshSignIn)
    {
        if (string.IsNullOrWhiteSpace(ownerScheme)
            || string.Equals(ownerScheme, KcAppLinkAuthentication.SchemeName, StringComparison.OrdinalIgnoreCase)
            || endpoints.ServiceProvider.GetService<IAuthenticationSchemeProvider>()?.GetSchemeAsync(ownerScheme).GetAwaiter().GetResult() is null)
        {
            throw new InvalidOperationException(OwnerSchemeMessage);
        }

        if (freshSignIn is null || !IsUsable(endpoints, options, ownerScheme, freshSignIn))
        {
            throw new InvalidOperationException(FreshSignInMessage);
        }
    }

    internal static void Pin(RouteHandlerBuilder builder, string ownerScheme)
    {
        builder.RequireScheme(ownerScheme);
        ((IEndpointConventionBuilder)builder).Finally(endpoint =>
        {
            foreach (var anonymous in endpoint.Metadata.OfType<IAllowAnonymous>().ToList())
            {
                endpoint.Metadata.Remove(anonymous);
            }
        });
    }

    /// <summary>
    /// Takes password and code only: what gives another app access is never confirmed with a passkey alone. A route that changes something
    /// once adds <c>AllowPasskeyProof</c> itself.
    /// </summary>
    internal static void DemandFreshSignIn(RouteHandlerBuilder builder, KcAppLinkFreshSignIn freshSignIn)
    {
        if (freshSignIn.PolicyName is { } policy)
        {
            // The app's own policy does not know the house.
            builder.RequireAuthorization(policy);
            builder.RefusedAtHouse().RequireOwnPage();
        }
        else
        {
            builder.RequireFreshOwnerSignIn();
        }
    }

    private static bool IsUsable(
        IEndpointRouteBuilder endpoints, CogiArtCommonOptions options, string ownerScheme, KcAppLinkFreshSignIn freshSignIn)
    {
        if (freshSignIn.PolicyName is not { } name)
        {
            return options.Auth.Enabled && string.Equals(ownerScheme, options.Auth.SchemeName, StringComparison.Ordinal);
        }

        // An app's own policy cannot demand an own proof.
        if (options.Auth.OwnProofPerAction)
        {
            return false;
        }

        var policy = endpoints.ServiceProvider.GetService<IAuthorizationPolicyProvider>()?.GetPolicyAsync(name).GetAwaiter().GetResult();
        return policy is not null && policy.AuthenticationSchemes.All(scheme => string.Equals(scheme, ownerScheme, StringComparison.Ordinal));
    }
}
