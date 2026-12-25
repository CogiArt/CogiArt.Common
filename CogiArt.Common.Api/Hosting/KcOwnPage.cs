// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The steps that are done on the app's own page: signing in, every entry of a password, code or proof, and everything that needs a fresh
/// sign-in or takes a stored key or token away for good. With <see cref="KcHostingOptions.FrameOrigins"/> set, a request for one of them needs an <c>Origin</c> that is the app's own;
/// any other request gets 403 with <see cref="KcFreshSignIn.HeaderName"/> = <see cref="KcFreshSignIn.OwnPageValue"/>, on which the page
/// offers the way to the app's own page. Without frame origins nothing is checked. The library's routes carry it; an app puts
/// <see cref="RequireOwnPage"/> on such routes of its own, or asks <see cref="IsElsewhere"/> in a route that is such a step only for some of its requests.
/// </summary>
public static class KcOwnPage
{
    private const string Title = "This is done on the app's own page.";

    /// <param name="builder">The route (or group) of such a step</param>
    public static TBuilder RequireOwnPage<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithWriteKind(KcWriteKind.OwnPage);

    /// <param name="http">The request</param>
    /// <returns>True when frame origins are set and the request does not come from the app's own page</returns>
    public static bool IsElsewhere(HttpContext http)
    {
        var hosting = http.RequestServices.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Hosting;
        return hosting.FrameOrigins is { Count: > 0 } && !KcOriginRuleMiddleware.IsFromOwnPage(http.Request, hosting);
    }

    internal static IResult? Refusal(HttpContext http) =>
        IsElsewhere(http) ? Refused(http) : null;

    internal static IResult Refused(HttpContext http) => KcFreshSignIn.Refused(http, KcFreshSignIn.OwnPageValue, Title);
}
