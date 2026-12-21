// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Adds the security headers of the server mode to every answer just before it starts (so refusals and error pages carry them too):
/// <c>X-Content-Type-Options: nosniff</c>, <c>X-Frame-Options: DENY</c>, <c>Referrer-Policy: no-referrer</c>, and the app's
/// <see cref="KcHostingOptions.ContentSecurityPolicy"/> and <see cref="KcHostingOptions.EffectivePermissionsPolicy"/> (a blank option sends none).
/// A header the app already set on the answer is kept; the check runs when the answer starts, after every callback of the app's own
/// middleware, so the app's header is never doubled. The API's <c>Cache-Control</c> rule stays in the app (it needs the app's API path).
/// </summary>
/// <param name="next">The next step of the request pipeline</param>
/// <param name="options">The hosting options</param>
public sealed class KcSecurityHeadersMiddleware(RequestDelegate next, IOptions<CogiArtCommonOptions> options)
{
    public const string ContentTypeOptions = "nosniff";
    public const string FrameOptions = "DENY";
    public const string ReferrerPolicyHeaderName = "Referrer-Policy";
    public const string ReferrerPolicy = "no-referrer";
    public const string PermissionsPolicyHeaderName = "Permissions-Policy";

    public Task InvokeAsync(HttpContext context)
    {
        var hosting = options.Value.Hosting;
        var permissionsPolicy = hosting.EffectivePermissionsPolicy(options.Value.Speech.Enabled);
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            SetUnlessPresent(headers, HeaderNames.XContentTypeOptions, ContentTypeOptions);
            SetUnlessPresent(headers, HeaderNames.XFrameOptions, FrameOptions);
            SetUnlessPresent(headers, ReferrerPolicyHeaderName, ReferrerPolicy);
            SetUnlessPresent(headers, HeaderNames.ContentSecurityPolicy, hosting.ContentSecurityPolicy);
            SetUnlessPresent(headers, PermissionsPolicyHeaderName, permissionsPolicy);
            return Task.CompletedTask;
        });

        return next(context);
    }

    internal static void SetUnlessPresent(IHeaderDictionary headers, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value) && !headers.ContainsKey(name))
        {
            headers[name] = value;
        }
    }
}
