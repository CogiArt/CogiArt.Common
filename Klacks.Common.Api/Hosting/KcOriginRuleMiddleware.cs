// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Klacks.Common.Api.Hosting;

/// <summary>
/// The Origin rule of the server mode for every state-changing request (any method but GET, HEAD, OPTIONS and TRACE), answered 403 with an
/// empty body: a <c>Sec-Fetch-Site</c> of <c>cross-site</c> or <c>same-site</c> (a sibling host under the same domain is another app); an
/// <c>Origin</c> header that is not exactly one value equal to the public origin (case ignored; <c>null</c> too); and, without
/// <c>Origin</c>, a request that carries a <c>Cookie</c> header unless <c>Sec-Fetch-Site</c> is <c>same-origin</c> (the rule runs before
/// authentication, so "carries a cookie" stands for "may be signed in by a cookie"). A write without cookie and without
/// <c>Origin</c> (a script or tool with a bearer token) passes. Exact paths (ordinal, no trailing slash, no case folding) in
/// <see cref="KcHostingOptions.OriginRuleExemptPaths"/> and, with the MCP area on, its route are not checked: those routes accept a
/// bearer token only and have their own rules. The app's own CSRF rule (e.g. a custom request header) stays in the app.
/// </summary>
/// <param name="next">The next step of the request pipeline</param>
/// <param name="options">The hosting options and the MCP route</param>
public sealed class KcOriginRuleMiddleware(RequestDelegate next, IOptions<KlacksCommonOptions> options)
{
    public const string FetchSiteHeaderName = "Sec-Fetch-Site";
    public const string SameOriginValue = "same-origin";
    public const string CrossSiteValue = "cross-site";
    public const string SameSiteValue = "same-site";

    public Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        if (IsSafe(request.Method) || ExemptPaths(options.Value).Contains(request.Path.Value ?? string.Empty))
        {
            return next(context);
        }

        if (IsRefused(request, options.Value.Hosting.NormalizedPublicOrigin))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }

        return next(context);
    }

    /// <summary>The exact paths the rule does not check: the app's exemptions and, with the MCP area on, its route.</summary>
    /// <param name="options">The library options</param>
    public static IReadOnlySet<string> ExemptPaths(KlacksCommonOptions options)
    {
        var paths = new HashSet<string>(options.Hosting.OriginRuleExemptPaths ?? [], StringComparer.Ordinal);
        if (options.Mcp.Enabled)
        {
            paths.Add(options.Mcp.Route);
        }

        return paths;
    }

    private static bool IsRefused(HttpRequest request, string? publicOrigin)
    {
        var fetchSite = request.Headers[FetchSiteHeaderName];
        if (fetchSite.Any(value => IsOneOf(value, CrossSiteValue, SameSiteValue)))
        {
            return true;
        }

        if (request.Headers.TryGetValue(HeaderNames.Origin, out var origins) && origins.Count > 0)
        {
            return origins.Count != 1 || publicOrigin is null || !string.Equals(origins[0], publicOrigin, StringComparison.OrdinalIgnoreCase);
        }

        return request.Headers.ContainsKey(HeaderNames.Cookie)
            && !(fetchSite.Count == 1 && IsOneOf(fetchSite[0], SameOriginValue));
    }

    private static bool IsOneOf(string? value, params string[] candidates) =>
        candidates.Any(candidate => string.Equals(value?.Trim(), candidate, StringComparison.OrdinalIgnoreCase));

    private static bool IsSafe(string method) =>
        HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method);
}
