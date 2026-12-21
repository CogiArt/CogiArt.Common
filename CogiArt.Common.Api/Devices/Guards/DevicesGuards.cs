// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Devices.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Devices.Guards;

/// <summary>
/// The check an app runs in its own tests against its built (or started) host, with any test framework; it returns the violations as
/// readable lines, empty when all is well. A device route (<see cref="KcDeviceEndpointMetadata"/>) must name a declared scope (or none,
/// the library's self routes), accept the device scheme alone and carry none of the owner's rules (the owner marker, the fresh sign-in,
/// the owner scheme). No other route may accept the device scheme. Every owner route of the area (<c>api/devices/…</c> except the
/// pairing call and the self routes) is pinned to the owner scheme alone.
/// </summary>
public static class DevicesGuards
{
    private const string OwnerRoutePrefix = "api/devices/";
    private const string UndeclaredScope = "A device route needs a scope the app did not declare in Devices.Scopes: ";
    private const string NotPinnedToDevice = "A device route does not accept the device scheme alone: ";
    private const string OwnerRuleOnDeviceRoute = "A device route carries an owner rule (owner marker, fresh sign-in or owner scheme): ";
    private const string ForeignDeviceAuth = "A route outside the device routes accepts the device scheme: ";
    private const string OwnerRouteNotPinned = "An owner route of the Devices area is not pinned to the owner scheme alone: ";
    private const string PairRoute = "api/devices/pair";
    private const char SchemeSeparator = ',';
    private const char PathSeparator = '/';

    /// <param name="services">The app's built services</param>
    /// <param name="ownerScheme">The app's owner scheme</param>
    public static IReadOnlyList<string> EndpointViolations(IServiceProvider services, string ownerScheme)
    {
        var scopes = services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Devices.Scopes;
        var violations = new List<string>();
        foreach (var endpoint in services.GetRequiredService<EndpointDataSource>().Endpoints)
        {
            var device = endpoint.Metadata.GetMetadata<KcDeviceEndpointMetadata>();
            if (device is null)
            {
                if (Names(endpoint, KcDevicesAuthentication.SchemeName))
                {
                    violations.Add(ForeignDeviceAuth + Name(endpoint));
                }

                if (IsOwnerRoute(endpoint) && !IsPinnedTo(endpoint, ownerScheme))
                {
                    violations.Add(OwnerRouteNotPinned + Name(endpoint));
                }

                continue;
            }

            if (device.Scope is not null && !scopes.Contains(device.Scope, StringComparer.Ordinal))
            {
                violations.Add(UndeclaredScope + Name(endpoint));
            }

            if (endpoint.Metadata.GetMetadata<KcOwnerEndpointMetadata>() is not null
                || endpoint.Metadata.GetMetadata<KcFreshSignInMetadata>() is not null
                || Names(endpoint, ownerScheme))
            {
                violations.Add(OwnerRuleOnDeviceRoute + Name(endpoint));
            }
            else if (!IsPinnedTo(endpoint, KcDevicesAuthentication.SchemeName))
            {
                violations.Add(NotPinnedToDevice + Name(endpoint));
            }
        }

        return violations;
    }

    private static bool IsOwnerRoute(Endpoint endpoint) =>
        Pattern(endpoint) is { } pattern
        && pattern.StartsWith(OwnerRoutePrefix, StringComparison.Ordinal)
        && !string.Equals(pattern, PairRoute, StringComparison.Ordinal);

    private static bool Names(Endpoint endpoint, string scheme) =>
        endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(data => SchemesOf(data.AuthenticationSchemes).Contains(scheme))
        || endpoint.Metadata.GetOrderedMetadata<AuthorizationPolicy>().Any(policy => policy.AuthenticationSchemes.Contains(scheme));

    private static bool IsPinnedTo(Endpoint endpoint, string scheme)
    {
        var policies = endpoint.Metadata.GetOrderedMetadata<AuthorizationPolicy>();
        return policies.Count > 0
            && policies.All(policy => policy.AuthenticationSchemes.Count == 1 && policy.AuthenticationSchemes[0] == scheme)
            && endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
                .All(data => data.AuthenticationSchemes is null || SchemesOf(data.AuthenticationSchemes).SequenceEqual([scheme]));
    }

    private static IEnumerable<string> SchemesOf(string? schemes) =>
        (schemes ?? string.Empty).Split(SchemeSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string? Pattern(Endpoint endpoint) => (endpoint as RouteEndpoint)?.RoutePattern.RawText?.TrimStart(PathSeparator);

    private static string Name(Endpoint endpoint) => endpoint.DisplayName ?? Pattern(endpoint) ?? nameof(Endpoint);
}
