// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The extra origins the Origin rule accepts in both modes (<see cref="KcHostingOptions.AllowedOrigins"/> only without the app's
/// cookies, <see cref="KcHostingOptions.AllowedCookieOrigins"/> and the Tauri origins with <see cref="KcHostingOptions.AllowTauriOrigins"/>
/// also with them, <see cref="KcHostingOptions.FrameOrigins"/> with the exceptions of <see cref="KcOwnPage"/>) and the host names of the local mode (this computer's names unless <see cref="KcHostingOptions.OmitLoopbackHosts"/>,
/// with <see cref="KcHostingOptions.AllowLanAccess"/> also <see cref="KcHostingOptions.LanHosts"/>). An origin is compared in its normal form:
/// scheme, host and a port other than the scheme's default, in lower case. Only <c>chrome-extension://*</c> and <c>moz-extension://*</c>
/// are wildcards: they accept every extension of that browser.
/// </summary>
public static class KcAllowedOrigins
{
    public const string WildcardHost = "*";
    public const string ChromeExtensionWildcard = "chrome-extension://*";
    public const string FirefoxExtensionWildcard = "moz-extension://*";

    public static readonly string[] TauriOrigins = ["tauri://localhost", "http://tauri.localhost", "https://tauri.localhost"];

    private static readonly string[] ExtensionWildcards = [ChromeExtensionWildcard, FirefoxExtensionWildcard];
    private const string RootPath = "/";
    private const char OpenBracket = '[';
    private const char CloseBracket = ']';

    /// <summary>The origin in its normal form; null when the value is not an origin (no host, a path, a query, user info or a wildcard).</summary>
    /// <param name="origin">An origin as configured or as sent in the <c>Origin</c> header</param>
    public static string? Normalize(string? origin)
    {
        if (string.IsNullOrWhiteSpace(origin)
            || origin.Contains(WildcardHost, StringComparison.Ordinal)
            || !Uri.TryCreate(origin.Trim(), UriKind.Absolute, out var uri)
            || uri.IsFile
            || uri.Host.Length == 0
            || uri.UserInfo.Length != 0
            || (uri.AbsolutePath.Length != 0 && uri.AbsolutePath != RootPath)
            || uri.Query.Length != 0
            || uri.Fragment.Length != 0)
        {
            return null;
        }

        return uri.GetLeftPart(UriPartial.Authority).ToLowerInvariant();
    }

    /// <summary>True for an origin or one of the two extension wildcards.</summary>
    /// <param name="entry">A configured entry of <see cref="KcHostingOptions.AllowedOrigins"/></param>
    public static bool IsValidEntry(string? entry) => IsExtensionWildcard(entry) || Normalize(entry) is not null;

    /// <summary>True for an exact origin (no wildcard), the only kind <see cref="KcHostingOptions.AllowedCookieOrigins"/> accepts.</summary>
    /// <param name="entry">A configured entry of <see cref="KcHostingOptions.AllowedCookieOrigins"/></param>
    public static bool IsValidCookieEntry(string? entry) => Normalize(entry) is not null;

    /// <summary>
    /// True when the origin is one of the app's extra origins (exact or a matching extension wildcard of
    /// <see cref="KcHostingOptions.AllowedOrigins"/>, an entry of <see cref="KcHostingOptions.AllowedCookieOrigins"/>, or Tauri when
    /// opted in). Whether it may also write with the app's cookies says <see cref="IsCookieAllowed"/>.
    /// </summary>
    /// <param name="origin">The value of the <c>Origin</c> header</param>
    /// <param name="hosting">The hosting options</param>
    public static bool IsAllowed(string? origin, KcHostingOptions hosting)
    {
        var normalized = Normalize(origin);
        if (normalized is null)
        {
            return false;
        }

        return IsCookieAllowed(origin, hosting) || IsListed(origin, hosting.AllowedOrigins);
    }

    /// <summary>True when the origin equals an exact entry of the list or matches one of its extension wildcards.</summary>
    /// <param name="origin">The value of the <c>Origin</c> header</param>
    /// <param name="entries">Origins and extension wildcards</param>
    public static bool IsListed(string? origin, IReadOnlyList<string>? entries)
    {
        var normalized = Normalize(origin);
        return normalized is not null && (entries ?? []).Any(entry => IsExtensionWildcard(entry)
            ? normalized.StartsWith(entry.Trim()[..^WildcardHost.Length], StringComparison.OrdinalIgnoreCase)
            : string.Equals(Normalize(entry), normalized, StringComparison.Ordinal));
    }

    /// <summary>
    /// True when the origin may write with the app's own cookies: an exact entry of <see cref="KcHostingOptions.AllowedCookieOrigins"/>
    /// or <see cref="KcHostingOptions.FrameOrigins"/> or, when opted in, a Tauri origin (the app's own window). An entry of <see cref="KcHostingOptions.AllowedOrigins"/> alone never
    /// is: such an origin (e.g. any browser extension) writes only without the app's cookies, with its own bearer token.
    /// </summary>
    /// <param name="origin">The value of the <c>Origin</c> header</param>
    /// <param name="hosting">The hosting options</param>
    public static bool IsCookieAllowed(string? origin, KcHostingOptions hosting)
    {
        var normalized = Normalize(origin);
        return normalized is not null
            && (IsOwnPageListed(origin, hosting)
                || (hosting.FrameOrigins ?? []).Any(entry => string.Equals(Normalize(entry), normalized, StringComparison.Ordinal)));
    }

    /// <summary>True for an entry of <see cref="KcHostingOptions.AllowedCookieOrigins"/> or, when opted in, a Tauri origin.</summary>
    internal static bool IsOwnPageListed(string? origin, KcHostingOptions hosting)
    {
        var normalized = Normalize(origin);
        return normalized is not null
            && (hosting.AllowedCookieOrigins ?? []).Concat(hosting.AllowTauriOrigins ? TauriOrigins : [])
                .Any(entry => string.Equals(Normalize(entry), normalized, StringComparison.Ordinal));
    }

    /// <summary>True for an entry of <see cref="KcHostingOptions.FrameOrigins"/>, also under another name of this computer.</summary>
    internal static bool IsFrame(string? origin, KcHostingOptions hosting) =>
        Normalize(origin) is { } normalized
        && (hosting.FrameOrigins ?? []).Any(entry => Normalize(entry) is { } frame && IsSamePlace(new Uri(frame), new Uri(normalized)));

    private static bool IsSamePlace(Uri left, Uri right) =>
        string.Equals(left.Scheme, right.Scheme, StringComparison.Ordinal) && left.Port == right.Port
        && (string.Equals(left.Host, right.Host, StringComparison.Ordinal) || (left.IsLoopback && right.IsLoopback));

    /// <summary>True for a host name or IP address without scheme, port, path or wildcard (an IPv6 address with or without brackets).</summary>
    /// <param name="host">A configured entry of <see cref="KcHostingOptions.LanHosts"/></param>
    public static bool IsValidHost(string? host) =>
        !string.IsNullOrWhiteSpace(host) && Uri.CheckHostName(Unbracket(host)) != UriHostNameType.Unknown;

    /// <summary>
    /// The host names the local mode accepts: this computer's names (not with <see cref="KcHostingOptions.OmitLoopbackHosts"/>) and, with
    /// LAN access, the LAN hosts (IPv6 in brackets).
    /// </summary>
    /// <param name="hosting">The hosting options</param>
    public static IReadOnlyList<string> LocalHosts(KcHostingOptions hosting) =>
        (hosting.OmitLoopbackHosts ? [] : KcHostingDefaults.LoopbackHostNames)
            .Concat(LanHostEntries(hosting))
            .ToList();

    /// <summary>The valid LAN hosts that count (only with LAN access), IPv6 in brackets.</summary>
    /// <param name="hosting">The hosting options</param>
    public static IReadOnlyList<string> LanHostEntries(KcHostingOptions hosting) =>
        hosting.AllowLanAccess ? (hosting.LanHosts ?? []).Where(IsValidHost).Select(Bracketed).ToList() : [];

    /// <summary>True when the host (as a browser writes it in an origin or <c>Host</c>, IPv6 in brackets) is one of the local hosts.</summary>
    /// <param name="host">The host part</param>
    /// <param name="hosting">The hosting options</param>
    public static bool IsLocalHost(string host, KcHostingOptions hosting) =>
        LocalHosts(hosting).Any(candidate => string.Equals(Unbracket(candidate), Unbracket(host), StringComparison.OrdinalIgnoreCase));

    private static bool IsExtensionWildcard(string? entry) =>
        entry is not null && ExtensionWildcards.Contains(entry.Trim(), StringComparer.OrdinalIgnoreCase);

    private static string Unbracket(string host) => host.Trim().TrimStart(OpenBracket).TrimEnd(CloseBracket);

    private static string Bracketed(string host)
    {
        var bare = Unbracket(host);
        return Uri.CheckHostName(bare) == UriHostNameType.IPv6 ? $"{OpenBracket}{bare}{CloseBracket}" : bare;
    }
}
