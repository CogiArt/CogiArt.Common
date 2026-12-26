// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using CogiArt.Common.Api.Hosting;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Common.Api.Confirm;

/// <summary>
/// The addresses under <see cref="KcConfirmRoutes.PagePrefix"/> of an app with an <see cref="IKcConfirmSource"/>:
/// <see cref="KcConfirmRoutes.Page"/> goes on to the user interface of the app, every other one is an empty 404. None of them is shown inside another page or shares a window group with the page that opened it.
/// </summary>
internal static class KcConfirmPage
{
    internal const string OpenerPolicyHeaderName = "Cross-Origin-Opener-Policy";
    internal const string OpenerPolicy = "same-origin";
    internal const string NoFrame = "frame-ancestors 'none'";

    /// <summary>Goes first in the pipeline: what is registered first runs last, after the headers of the app and of the library.</summary>
    internal static void KeepToItself(IApplicationBuilder app) =>
        app.Use((context, following) =>
        {
            if (IsInside(context.Request.Path))
            {
                context.Response.OnStarting(() =>
                {
                    var headers = context.Response.Headers;
                    headers[HeaderNames.XFrameOptions] = KcSecurityHeadersMiddleware.FrameOptions;
                    headers[OpenerPolicyHeaderName] = OpenerPolicy;
                    // A policy of its own next to the app's: a browser applies both.
                    headers.Append(HeaderNames.ContentSecurityPolicy, NoFrame);
                    return Task.CompletedTask;
                });
            }

            return following(context);
        });

    internal static void RefuseOtherKinds(IApplicationBuilder app) =>
        app.Use((context, following) =>
        {
            if (!IsInside(context.Request.Path) || context.Request.Path == KcConfirmRoutes.Page)
            {
                return following(context);
            }

            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        });

    // A client-side router reads further slashes and ";" parameters as the same address.
    private static bool IsInside(PathString path)
    {
        var first = (path.Value ?? string.Empty).TrimStart('/').Split('/', ';')[0];
        return string.Equals("/" + first, KcConfirmRoutes.PagePrefix, StringComparison.OrdinalIgnoreCase);
    }
}
