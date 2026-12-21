// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Demo.Api;

/// <summary>
/// Endpoint filter the demo attaches to every library endpoint that writes (every kind but Read): a request without the header
/// <c>X-Kc-Demo-Request: 1</c> is refused with 403 before the library sees it. It proves that the app, not the library, decides the
/// policy per endpoint kind.
/// </summary>
public sealed class DemoRequestHeaderFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var headers = context.HttpContext.Request.Headers;
        if (!headers.TryGetValue(DemoSettings.RequestHeader, out var value) || value != DemoSettings.RequestHeaderValue)
        {
            return Results.Problem(title: DemoSettings.MissingHeaderTitle, statusCode: StatusCodes.Status403Forbidden);
        }

        return await next(context);
    }
}