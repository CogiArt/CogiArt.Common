// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// The cookie that binds an attempt to the browser that started it. Its name carries the attempt id, so two windows do not disturb
/// each other.
/// </summary>
internal static class SignInAttemptCookie
{
    private const string Prefix = "kc_signin_";
    private const string IdFormat = "N";

    internal static void Write(HttpContext context, KcHostingMode mode, Guid attemptId, string verifier)
    {
        var cookie = KcHostingCookies.Options(mode);
        cookie.MaxAge = SignInLimits.AttemptLifetime;
        context.Response.Cookies.Append(Name(mode, attemptId), verifier, cookie);
    }

    internal static string? Read(HttpContext context, KcHostingMode mode, Guid attemptId) =>
        context.Request.Cookies[Name(mode, attemptId)];

    internal static void Delete(HttpContext context, KcHostingMode mode, Guid attemptId) =>
        context.Response.Cookies.Delete(Name(mode, attemptId), KcHostingCookies.Options(mode));

    /// <summary>The attempts this browser still holds a cookie of: started, and no finish answer arrived yet.</summary>
    internal static List<(Guid AttemptId, string Verifier)> Held(HttpContext context, KcHostingMode mode)
    {
        var prefix = KcHostingCookies.Name(Prefix, mode);
        return context.Request.Cookies
            .Where(cookie => cookie.Key.StartsWith(prefix, StringComparison.Ordinal))
            .Select(cookie => (
                AttemptId: Guid.TryParseExact(cookie.Key[prefix.Length..], IdFormat, out var id) ? id : Guid.Empty,
                Verifier: cookie.Value))
            .Where(held => held.AttemptId != Guid.Empty)
            .Take(SignInLimits.MaxOpenAttempts)
            .ToList();
    }

    private static string Name(KcHostingMode mode, Guid attemptId) =>
        KcHostingCookies.Name(Prefix + attemptId.ToString(IdFormat), mode);
}
