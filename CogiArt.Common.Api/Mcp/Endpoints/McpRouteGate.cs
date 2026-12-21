// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Mcp.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Common.Api.Mcp.Endpoints;

/// <summary>
/// Wraps the SDK's request delegate of the MCP route, so the app places no middleware of its own. It runs after the app's
/// authentication and authorization (the token is already checked) and answers with an empty body: an <c>Origin</c> the rule refuses is
/// 403 (<see cref="McpOriginRule"/>; the token handler already refused it before counting anything, this is the second line), a body over <see cref="KcMcpOptions.MaxRequestBodyBytes"/> is 413 (by its length, or by reading
/// at most that much of a body without one), a call over the per-token, per-owner or global call limit is 429 (<see cref="McpCallLimiter"/>;
/// the SDK refuses batches, so one POST is one message). <see cref="RefuseOtherMethods"/> answers every other method on the route with
/// 405 and <c>Allow: POST</c>, and a POST the MCP endpoint did not take (its body is not JSON, so routing passed it on) with 415. Every answer carries <c>Cache-Control: no-store</c>.
/// </summary>
internal static class McpRouteGate
{
    internal static async Task InvokeAsync(HttpContext context, RequestDelegate inner)
    {
        NoStore(context);
        var services = context.RequestServices;
        var mcp = services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Mcp;
        if (McpOriginRule.IsRefused(context.Request, mcp))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        if (!await BodyFitsAsync(context.Request, mcp.MaxRequestBodyBytes))
        {
            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            return;
        }

        var caller = McpCallerReader.Read(context.User);
        if (caller is null)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        if (!services.GetRequiredService<McpCallLimiter>().TryAcquire(caller))
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            return;
        }

        await inner(context);
    }

    internal static Task RefuseOtherMethods(HttpContext context)
    {
        NoStore(context);
        if (HttpMethods.IsPost(context.Request.Method))
        {
            context.Response.StatusCode = StatusCodes.Status415UnsupportedMediaType;
            return Task.CompletedTask;
        }

        context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
        context.Response.Headers.Allow = HttpMethods.Post;
        return Task.CompletedTask;
    }

    private static void NoStore(HttpContext context) =>
        context.Response.OnStarting(() =>
        {
            context.Response.Headers.CacheControl = KcMcpAuthentication.NoStore;
            return Task.CompletedTask;
        });

    private static async Task<bool> BodyFitsAsync(HttpRequest request, int maxBytes)
    {
        if (request.ContentLength is { } length)
        {
            return length <= maxBytes;
        }

        var body = await BoundedBodyReader.ReadAsync(request.Body, maxBytes, request.HttpContext.RequestAborted);
        if (body is null)
        {
            return false;
        }

        request.Body = new MemoryStream(body, writable: false);
        request.ContentLength = body.Length;
        return true;
    }
}
