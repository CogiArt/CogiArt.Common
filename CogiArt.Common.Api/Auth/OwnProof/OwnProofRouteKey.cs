// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CogiArt.Common.Api.Auth.OwnProof;

/// <summary>
/// The fixed key of the endpoint a request reached, for the server log: method and route as registered, nothing the caller typed.
/// </summary>
internal static class OwnProofRouteKey
{
    internal static string Of(HttpContext http) =>
        http.GetEndpoint() is RouteEndpoint endpoint
            ? $"{endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods[0]} {endpoint.RoutePattern.RawText?.TrimStart('/')}"
            : string.Empty;
}
