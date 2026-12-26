// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Security.Cryptography;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Auth.OwnProof;
using CogiArt.Common.Api.Core.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;

namespace CogiArt.Common.Api.Auth.Passkeys;

/// <summary>
/// Lets a passkey be the own proof of a route. Without <see cref="AllowPasskeyProof"/> a route takes password and code only, and so do
/// the routes that change the password, the authenticator, the recovery codes or the passkeys. A request that carries a passkey is read
/// to its end before the route binds it, so its content can be compared with what the challenge was made for.
/// </summary>
public static class KcPasskeyProof
{
    private const string UnusableMessage = "A route needs its request delegate before it can take a passkey.";

    private static readonly object BodyHash = new();

    /// <param name="builder">The route; it asks for the proof itself (<see cref="KcFreshSignIn"/>)</param>
    public static TBuilder AllowPasskeyProof<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.WithMetadata(KcPasskeyProofMetadata.Instance);
        builder.Add(endpoint =>
        {
            var inner = endpoint.RequestDelegate ?? throw new InvalidOperationException(UnusableMessage);
            endpoint.RequestDelegate = http => InvokeAsync(http, inner);
        });
        return builder;
    }

    internal static bool IsAllowed(HttpContext http) => http.GetEndpoint()?.Metadata.GetMetadata<KcPasskeyProofMetadata>() is not null;

    /// <returns>The request as it arrived; null when its content was not held</returns>
    internal static PasskeyAction? ActionOf(HttpContext http) =>
        http.Items.TryGetValue(BodyHash, out var hash)
            ? PasskeyAction.Of(http.Request.Method, http.Request.GetEncodedPathAndQuery(), (string?)hash)
            : null;

    private static async Task InvokeAsync(HttpContext http, RequestDelegate inner)
    {
        if (OwnProofHeader.Read(http.Request).Payload?.Passkey is not null)
        {
            var body = await ReadAsync(http);
            if (body is null)
            {
                http.Response.Headers.CacheControl = AuthEndpointTexts.NoStore;
                http.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                return;
            }

            http.Items[BodyHash] = body.Length == 0 ? null : Base64Url.EncodeToString(SHA256.HashData(body));
            http.Request.Body = new MemoryStream(body, writable: false);
        }

        await inner(http);
    }

    private static async Task<byte[]?> ReadAsync(HttpContext http)
    {
        if (http.Request.ContentLength > PasskeyDefaults.MaxBodyBytes)
        {
            return null;
        }

        try
        {
            return await BoundedBodyReader.ReadAsync(http.Request.Body, PasskeyDefaults.MaxBodyBytes, http.RequestAborted);
        }
        catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return null;
        }
    }
}
