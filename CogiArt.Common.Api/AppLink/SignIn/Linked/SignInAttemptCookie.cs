// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// The cookie that binds an attempt to the browser that started it. Its name carries the link id, so two apps on one host leave each
/// other's cookies alone, and the attempt id, so two windows do not disturb each other.
/// </summary>
internal static class SignInAttemptCookie
{
    private const string Prefix = "kc_signin_";
    private const string IdFormat = "N";
    private const string Separator = "_";

    internal static void Write(HttpContext context, KcHostingMode mode, Guid linkId, Guid attemptId, string verifier)
    {
        var cookie = KcHostingCookies.Options(mode);
        cookie.MaxAge = SignInLimits.AttemptLifetime;
        context.Response.Cookies.Append(Name(mode, linkId, attemptId), verifier, cookie);
    }

    internal static string? Read(HttpContext context, KcHostingMode mode, Guid linkId, Guid attemptId) =>
        context.Request.Cookies[Name(mode, linkId, attemptId)];

    internal static void Delete(HttpContext context, KcHostingMode mode, Guid linkId, Guid attemptId) =>
        context.Response.Cookies.Delete(Name(mode, linkId, attemptId), KcHostingCookies.Options(mode));

    /// <summary>The attempts over this link this browser still holds a cookie of: started, and no finish answer arrived yet.</summary>
    /// <param name="context">The request</param>
    /// <param name="mode">The hosting mode</param>
    /// <param name="linkId">The app's present link; none is held for an empty id</param>
    internal static List<(Guid AttemptId, string Verifier)> Held(HttpContext context, KcHostingMode mode, Guid linkId)
    {
        var prefix = KcHostingCookies.Name(LinkPrefix(linkId), mode);
        return context.Request.Cookies
            .Where(cookie => cookie.Key.StartsWith(prefix, StringComparison.Ordinal))
            .Select(cookie => (
                AttemptId: Guid.TryParseExact(cookie.Key[prefix.Length..], IdFormat, out var id) ? id : Guid.Empty,
                Verifier: cookie.Value))
            .Where(held => held.AttemptId != Guid.Empty)
            .ToList();
    }

    private static string Name(KcHostingMode mode, Guid linkId, Guid attemptId) =>
        KcHostingCookies.Name(LinkPrefix(linkId) + attemptId.ToString(IdFormat), mode);

    private static string LinkPrefix(Guid linkId) => Prefix + linkId.ToString(IdFormat) + Separator;
}
