// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Names and settings of the app's own cookies for the hosting mode (session, sign-in, antiforgery). In the server mode the name gets the
/// <c>__Host-</c> prefix and the cookie is always Secure, path <c>/</c>, without Domain (so a sibling host cannot set or overwrite it);
/// locally the plain name and Secure only on https (the local app runs on http). Both: HttpOnly, SameSite Strict. The base name must be a
/// cookie token without the prefix (letters, digits, <c>-</c>, <c>_</c>, <c>.</c>).
/// </summary>
public static class KcHostingCookies
{
    public const string HostPrefix = "__Host-";
    public const string RootPath = "/";
    public const string SecurePrefix = "__Secure-";
    private const string AllowedPunctuation = "-_.";
    public const string InvalidBaseNameMessage =
        "A cookie base name must be letters, digits, '-', '_' or '.' and must not start with the __Host- or __Secure- prefix.";

    /// <summary>The cookie name for the mode.</summary>
    /// <param name="baseName">The name without prefix</param>
    /// <param name="mode">The hosting mode</param>
    public static string Name(string baseName, KcHostingMode mode)
    {
        Validate(baseName);
        return mode == KcHostingMode.Server ? HostPrefix + baseName : baseName;
    }

    /// <summary>Cookie options for writing the cookie by hand (<c>Response.Cookies.Append(Name(...), value, Options(...))</c>).</summary>
    /// <param name="mode">The hosting mode</param>
    public static CookieOptions Options(KcHostingMode mode) => new()
    {
        Secure = mode == KcHostingMode.Server,
        Path = RootPath,
        Domain = null,
        HttpOnly = true,
        SameSite = SameSiteMode.Strict,
    };

    /// <summary>Sets name and flags on a framework cookie (authentication, session, antiforgery).</summary>
    /// <param name="cookie">The framework's cookie builder</param>
    /// <param name="baseName">The name without prefix</param>
    /// <param name="mode">The hosting mode</param>
    public static void Apply(CookieBuilder cookie, string baseName, KcHostingMode mode)
    {
        cookie.Name = Name(baseName, mode);
        cookie.SecurePolicy = mode == KcHostingMode.Server ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
        cookie.Path = RootPath;
        cookie.Domain = null;
        cookie.HttpOnly = true;
        cookie.SameSite = SameSiteMode.Strict;
    }

    private static void Validate(string baseName)
    {
        if (string.IsNullOrEmpty(baseName)
            || baseName.StartsWith(HostPrefix, StringComparison.OrdinalIgnoreCase)
            || baseName.StartsWith(SecurePrefix, StringComparison.OrdinalIgnoreCase)
            || !baseName.All(character => char.IsAsciiLetterOrDigit(character) || AllowedPunctuation.Contains(character)))
        {
            throw new ArgumentException(InvalidBaseNameMessage, nameof(baseName));
        }
    }
}
