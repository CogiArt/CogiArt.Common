// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.Core.Text;

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>
/// What an entry of the switcher may look like. The source applies it before it answers and the linked app again to what it received: a
/// link in a page leads to an https origin, and to http on this computer only while the source itself runs that way; name and role are
/// short plain text.
/// </summary>
public static partial class SignInAppRules
{
    /// <summary>The role of the source itself; no connected app can carry it.</summary>
    public const string SourceRole = "house";

    public const int MaxApps = 20;

    /// <param name="sourceAddress">The source's configured address, or the one in the app's own link; never what a request says</param>
    /// <returns>True when the source is a program on this computer under http, so the other apps may be too</returns>
    public static bool AllowsLoopbackHttp(string? sourceAddress) =>
        AppLinkReturnOrigin.Normalize(sourceAddress) is { } origin && origin.StartsWith(Uri.UriSchemeHttp + Uri.SchemeDelimiter, StringComparison.Ordinal);

    /// <param name="name">What the app is called</param>
    /// <param name="role">Picks its sign</param>
    /// <param name="origin">Where it opens</param>
    /// <param name="allowLoopbackHttp">See <see cref="AllowsLoopbackHttp"/></param>
    /// <returns>The entry in its one spelling; null when it has no name or no clean origin</returns>
    public static SignInAppEntry? Clean(string? name, string? role, string? origin, bool allowLoopbackHttp)
    {
        var cleanName = TextSanitizer.CleanName(name ?? string.Empty, AppLinkLimits.NameLength);
        return cleanName.Length > 0 && AppLinkReturnOrigin.Normalize(origin, httpsOnly: !allowLoopbackHttp) is { } cleanOrigin
            ? new SignInAppEntry(cleanName, CleanRole(role), cleanOrigin)
            : null;
    }

    private static string? CleanRole(string? role) =>
        role is not null && role != SourceRole && RoleName().IsMatch(role) ? role : null;

    [GeneratedRegex(@"\A[a-z][a-z0-9-]{0,19}\z")]
    private static partial Regex RoleName();
}
