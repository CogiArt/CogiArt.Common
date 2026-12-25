// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The Origin rule (both modes; the local mode can opt out with <see cref="KcHostingOptions.LocalOriginRuleEnabled"/>) for every state-changing request (any method but GET, HEAD, OPTIONS and TRACE) and every WebSocket
/// upgrade (<c>Upgrade: websocket</c>, any method: a socket stays open for writes and the browser sends no preflight), answered 403 with an
/// empty body. An <c>Origin</c> that is exactly one value and one of the app's extra origins (<see cref="KcAllowedOrigins"/>: e.g. a
/// browser extension, Tauri when opted in) or, in the local mode, the API's own origin under a local host name (same scheme and port;
/// not with <see cref="KcHostingOptions.ExplicitOwnOriginsOnly"/>) passes; an extra origin of <see cref="KcHostingOptions.AllowedOrigins"/> only while the request carries none of the app's cookies
/// (see below), unless it is also listed in <see cref="KcHostingOptions.AllowedCookieOrigins"/> or is a Tauri origin, so an installed
/// extension can never make a write signed by the app's cookies. Otherwise refused: a <c>Sec-Fetch-Site</c> of <c>cross-site</c> or <c>same-site</c> (a sibling host under the same domain is
/// another app); an <c>Origin</c> header that is not exactly one value equal to the public origin of the server mode (case ignored;
/// <c>null</c> too); and, without
/// <c>Origin</c>, a request that carries one of the app's own cookies (<see cref="KcHostingOptions.OriginRuleCookieNames"/>; none
/// declared: any cookie) unless <c>Sec-Fetch-Site</c> is <c>same-origin</c> (the rule runs before authentication, so "carries an app
/// cookie" stands for "may be signed in by a cookie"). A write without an app cookie and without <c>Origin</c> (a script or tool with a
/// bearer token, even with a stray CDN or cookie-jar cookie) passes. Exact paths (ordinal, no trailing slash, no case folding) in
/// <see cref="KcHostingOptions.OriginRuleExemptPaths"/> and, with the MCP area on, its route are not checked: those routes accept a
/// bearer token only and have their own rules. The app's own CSRF rule (e.g. a custom request header) stays in the app.
/// </summary>
/// <param name="next">The next step of the request pipeline</param>
/// <param name="options">The hosting options and the MCP route</param>
public sealed class KcOriginRuleMiddleware(RequestDelegate next, IOptions<CogiArtCommonOptions> options)
{
    public const string FetchSiteHeaderName = "Sec-Fetch-Site";
    public const string SameOriginValue = "same-origin";
    public const string CrossSiteValue = "cross-site";
    public const string SameSiteValue = "same-site";
    public const string WebSocketUpgradeValue = "websocket";
    private const int HttpDefaultPort = 80;
    private const int HttpsDefaultPort = 443;

    public Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        if (!IsWrite(context) || ExemptPaths(options.Value).Contains(request.Path.Value ?? string.Empty))
        {
            return next(context);
        }

        if (IsRefused(request, options.Value.Hosting))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }

        return next(context);
    }

    /// <summary>The exact paths the rule does not check: the app's exemptions and, with the MCP area on, its route.</summary>
    /// <param name="options">The library options</param>
    public static IReadOnlySet<string> ExemptPaths(CogiArtCommonOptions options)
    {
        var paths = new HashSet<string>(options.Hosting.OriginRuleExemptPaths ?? [], StringComparer.Ordinal);
        if (options.Mcp.Enabled)
        {
            paths.Add(options.Mcp.Route);
        }

        return paths;
    }

    /// <summary>
    /// True when the request may be signed in by one of the app's own cookies (<see cref="KcHostingOptions.OriginRuleCookieNames"/>, the
    /// base name with and without the <c>__Host-</c> prefix); without declared names (blank entries do not count) any cookie counts (fail
    /// closed).
    /// </summary>
    /// <param name="request">The request</param>
    /// <param name="cookieNames">The app's declared cookie names</param>
    public static bool CarriesAppCookie(HttpRequest request, IReadOnlyList<string>? cookieNames)
    {
        var names = (cookieNames ?? []).Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name.Trim()).ToList();
        if (names.Count == 0)
        {
            return request.Headers.ContainsKey(HeaderNames.Cookie);
        }

        return names.Any(name => request.Cookies.ContainsKey(name) || request.Cookies.ContainsKey(KcHostingCookies.HostPrefix + name));
    }

    private static bool IsRefused(HttpRequest request, KcHostingOptions hosting)
    {
        var fetchSite = request.Headers[FetchSiteHeaderName];
        var crossFetch = fetchSite.Any(value => IsOneOf(value, CrossSiteValue, SameSiteValue));
        if (request.Headers.TryGetValue(HeaderNames.Origin, out var origins) && origins.Count > 0)
        {
            if (origins.Count != 1)
            {
                return true;
            }

            var origin = origins[0];
            if ((KcAllowedOrigins.IsAllowed(origin, hosting)
                    && (KcAllowedOrigins.IsCookieAllowed(origin, hosting) || !CarriesAppCookie(request, hosting.OriginRuleCookieNames)))
                || (!hosting.IsServer && !hosting.ExplicitOwnOriginsOnly && IsLocalOwnOrigin(origin, request, hosting)))
            {
                return false;
            }

            return crossFetch
                || hosting.NormalizedPublicOrigin is not { } publicOrigin
                || !hosting.IsServer
                || !string.Equals(origin, publicOrigin, StringComparison.OrdinalIgnoreCase);
        }

        return crossFetch
            || (CarriesAppCookie(request, hosting.OriginRuleCookieNames) && !(fetchSite.Count == 1 && IsOneOf(fetchSite[0], SameOriginValue)));
    }

    /// <summary>True when the request names exactly one <c>Origin</c> and it is the app's own page, never one of <see cref="KcHostingOptions.FrameOrigins"/>.</summary>
    internal static bool IsFromOwnPage(HttpRequest request, KcHostingOptions hosting)
    {
        if (!request.Headers.TryGetValue(HeaderNames.Origin, out var origins) || origins.Count != 1 || KcAllowedOrigins.IsFrame(origins[0], hosting))
        {
            return false;
        }

        var origin = origins[0];
        return hosting.IsServer
            ? hosting.NormalizedPublicOrigin is { } publicOrigin && string.Equals(origin, publicOrigin, StringComparison.OrdinalIgnoreCase)
            : KcAllowedOrigins.IsOwnPageListed(origin, hosting) || (!hosting.ExplicitOwnOriginsOnly && IsLocalOwnOrigin(origin, request, hosting));
    }

    /// <summary>
    /// Local mode: the origin is the API's own under any of the local host names (127.0.0.1, localhost and [::1] are one computer; with LAN
    /// access also the LAN hosts): same scheme as the request and same port as its <c>Host</c>. A browser labels localhost against
    /// 127.0.0.1 cross-site, so this check comes before the fetch-site one. With LAN access a loopback name counts only when the
    /// connection itself is loopback: for another device <c>localhost</c> is that device, not the API (no client address, e.g. a Unix
    /// socket, does not count as loopback).
    /// </summary>
    private static bool IsLocalOwnOrigin(string? origin, HttpRequest request, KcHostingOptions hosting)
    {
        if (KcAllowedOrigins.Normalize(origin) is null || !Uri.TryCreate(origin!.Trim(), UriKind.Absolute, out var uri))
        {
            return false;
        }

        var requestPort = request.Host.Port ?? (request.IsHttps ? HttpsDefaultPort : HttpDefaultPort);
        return string.Equals(uri.Scheme, request.Scheme, StringComparison.OrdinalIgnoreCase)
            && uri.Port == requestPort
            && KcAllowedOrigins.IsLocalHost(uri.Host, hosting)
            && (!hosting.AllowLanAccess || !IsLoopbackName(uri.Host) || IsLoopbackConnection(request.HttpContext.Connection.RemoteIpAddress));
    }

    private static bool IsLoopbackName(string host) =>
        KcHostingDefaults.LoopbackHostNames.Contains(host, StringComparer.OrdinalIgnoreCase);

    private static bool IsLoopbackConnection(IPAddress? address) =>
        address is not null && IPAddress.IsLoopback(address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address);

    /// <returns>True for every method but GET, HEAD, OPTIONS and TRACE, and for a WebSocket upgrade with any</returns>
    internal static bool IsWrite(HttpContext context) => !IsSafe(context.Request.Method) || IsWebSocketUpgrade(context);

    private static bool IsWebSocketUpgrade(HttpContext context) =>
        context.WebSockets.IsWebSocketRequest
        || context.Request.Headers[HeaderNames.Upgrade].Any(value => value?.Contains(WebSocketUpgradeValue, StringComparison.OrdinalIgnoreCase) == true);

    private static bool IsOneOf(string? value, params string[] candidates) =>
        candidates.Any(candidate => string.Equals(value?.Trim(), candidate, StringComparison.OrdinalIgnoreCase));

    internal static bool IsSafe(string method) =>
        HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method);
}
