// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The identity ping of the desktop shell: <c>GET api/instance/ping?nonce=</c> with exactly 64 hex digits answers
/// <c>{"proof": "..."}</c>, the HMAC-SHA256 of the nonce under this start's secret. Anonymous, but only for a caller on this computer
/// that did not come through a proxy, and never in the server mode; anyone else gets 404.
/// </summary>
public static class KcInstanceProofEndpoints
{
    public const string PingRoute = "api/instance/ping";

    private const int NonceHexDigits = 64;

    private static readonly string[] ProxyHeaders = ["X-Forwarded-For", "Forwarded", "X-Real-IP"];

    /// <summary>
    /// Maps the ping and, once the app listens, writes this start's secret into the data folder; so a second start that cannot take the
    /// port leaves the running one's file alone. In the server mode nothing is written.
    /// </summary>
    /// <param name="routes">The app</param>
    /// <param name="dataFolder">The app's data folder; the secret is its file <c>instance-secret</c></param>
    public static IEndpointRouteBuilder MapCogiArtCommonInstanceProof(this IEndpointRouteBuilder routes, string dataFolder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataFolder);
        var secret = new KcInstanceSecret(dataFolder);
        var isServer = routes.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Hosting.IsServer;
        if (!isServer)
        {
            routes.ServiceProvider.GetRequiredService<IHostApplicationLifetime>().ApplicationStarted.Register(secret.Publish);
        }

        routes.MapGet(PingRoute, (HttpContext context, string? nonce) =>
        {
            if (isServer || !FromThisComputer(context))
            {
                return Results.NotFound();
            }

            return nonce is { Length: NonceHexDigits } && nonce.All(char.IsAsciiHexDigit)
                ? Results.Ok(new KcInstanceProof(secret.Prove(Convert.FromHexString(nonce))))
                : Results.BadRequest();
        }).AllowAnonymous();
        return routes;
    }

    private static bool FromThisComputer(HttpContext context) =>
        context.Connection.RemoteIpAddress is { } remote && IPAddress.IsLoopback(remote)
        && !ProxyHeaders.Any(context.Request.Headers.ContainsKey);
}
