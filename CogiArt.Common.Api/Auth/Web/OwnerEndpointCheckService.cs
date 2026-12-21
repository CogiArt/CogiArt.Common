// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Auth.Web;

/// <summary>
/// Start check of the Auth area: every mapped endpoint marked <see cref="KcOwnerEndpointMetadata"/> must carry an authorization
/// requirement (an authorize attribute or a policy, and no allow-anonymous). Unprotected ones stop the start in the server mode and are
/// logged as a warning in the local mode; the message names their routes.
/// It runs after every hosted service started (the web server builds the endpoint list when it starts), so a refusal stops the host
/// right after the server began listening; a host without routing (no endpoint list) is not checked.
/// </summary>
/// <param name="services">Gives the app's endpoint list, if the host has routing</param>
/// <param name="options">The hosting mode</param>
/// <param name="logger">Writes the warning of the local mode</param>
internal sealed class OwnerEndpointCheckService(
    IServiceProvider services, IOptions<CogiArtCommonOptions> options, ILogger<OwnerEndpointCheckService> logger) : IHostedLifecycleService
{
    private const string RouteSeparator = ", ";

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken)
    {
        if (services.GetService(typeof(EndpointDataSource)) is not EndpointDataSource endpoints)
        {
            return Task.CompletedTask;
        }

        var unprotected = Unprotected(endpoints.Endpoints);
        if (unprotected.Count == 0)
        {
            return Task.CompletedTask;
        }

        var message = $"{KcAuthOptions.UnprotectedOwnerEndpointsMessage} {string.Join(RouteSeparator, unprotected)}";
        if (options.Value.Hosting.IsServer)
        {
            throw new InvalidOperationException(message);
        }

        logger.LogWarning("{Problem}", message);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    internal static IReadOnlyList<string> Unprotected(IEnumerable<Endpoint> endpoints) =>
        endpoints
            .Where(endpoint => endpoint.Metadata.GetMetadata<KcOwnerEndpointMetadata>() is not null && !IsProtected(endpoint))
            .Select(endpoint => endpoint is RouteEndpoint route ? route.RoutePattern.RawText ?? endpoint.DisplayName ?? string.Empty : endpoint.DisplayName ?? string.Empty)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

    private static bool IsProtected(Endpoint endpoint) =>
        endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null
        && (endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Count > 0 || endpoint.Metadata.GetMetadata<AuthorizationPolicy>() is not null);
}