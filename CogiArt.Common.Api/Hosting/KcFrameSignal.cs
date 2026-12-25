// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Says that this app knows the kinds of its writing routes: <c>GET</c> <see cref="Path"/> answers <c>{"writeRules":1}</c> while
/// <see cref="KcHostingOptions.FrameOrigins"/> is set. The proxy of the frame passes writes only to an app that answers 200 with JSON and
/// at least the version it needs. Without frame origins the path is not taken.
/// </summary>
public static class KcFrameSignal
{
    public const string Path = "/api/common/frame";

    /// <summary>Raised when the rules an app applies change in a way the frame has to know.</summary>
    public const int WriteRules = 1;

    private const string NoStore = "no-store";

    internal static void Use(IApplicationBuilder app) =>
        app.Use((context, following) =>
        {
            if (!HttpMethods.IsGet(context.Request.Method) || context.Request.Path != Path)
            {
                return following(context);
            }

            context.Response.Headers[HeaderNames.CacheControl] = NoStore;
            return context.Response.WriteAsJsonAsync(new KcFrameSignalAnswer(WriteRules), context.RequestAborted);
        });
}
