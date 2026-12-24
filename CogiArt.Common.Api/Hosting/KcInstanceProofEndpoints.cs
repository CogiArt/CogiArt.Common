// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The identity ping of the desktop shell: <c>GET api/instance/ping?nonce=</c> with exactly 64 hex digits answers
/// <c>{"proof": "..."}</c>, the HMAC-SHA256 of the nonce under this start's secret. Anonymous, but only for a caller on this computer
/// that did not come through a proxy, and never in the server mode; anyone else gets 404. Until the secret is written it answers 503.
/// </summary>
public static class KcInstanceProofEndpoints
{
    public const string PingRoute = "api/instance/ping";

    private const int NonceHexDigits = 64;

    private static readonly string[] ProxyHeaders = ["X-Forwarded-For", "Forwarded", "X-Real-IP"];

    /// <summary>
    /// Maps the ping and hands this start's secret to <see cref="KcInstanceSecretPublisher"/>, which writes it into the data folder once
    /// the app listens: a second start that cannot take the port writes nothing. A folder that cannot be written fails the start. In the
    /// server mode nothing is written. Needs <c>AddCogiArtCommon</c>; call it before the app runs.
    /// </summary>
    /// <param name="routes">The app</param>
    /// <param name="dataFolder">The app's data folder; the secret is its file <c>instance-secret</c></param>
    public static IEndpointRouteBuilder MapCogiArtCommonInstanceProof(this IEndpointRouteBuilder routes, string dataFolder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataFolder);
        var secret = new KcInstanceSecret(dataFolder);
        var publisher = routes.ServiceProvider.GetRequiredService<KcInstanceSecretPublisher>();
        var isServer = routes.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Hosting.IsServer;
        if (!isServer)
        {
            publisher.Secret = secret;
        }

        routes.MapGet(PingRoute, (HttpContext context, string? nonce) =>
        {
            if (isServer || !FromThisComputer(context))
            {
                return Results.NotFound();
            }

            if (nonce is not { Length: NonceHexDigits } || !nonce.All(char.IsAsciiHexDigit))
            {
                return Results.BadRequest();
            }

            return publisher.Published
                ? Results.Ok(new KcInstanceProof(secret.Prove(Convert.FromHexString(nonce))))
                : Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }).AllowAnonymous();
        return routes;
    }

    private static bool FromThisComputer(HttpContext context) =>
        context.Connection.RemoteIpAddress is { } remote && IPAddress.IsLoopback(remote)
        && !ProxyHeaders.Any(context.Request.Headers.ContainsKey);
}
