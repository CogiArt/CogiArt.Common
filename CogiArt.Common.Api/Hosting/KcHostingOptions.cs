// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The hosting area: how the app is reached. <see cref="Mode"/> (default <see cref="KcHostingMode.Local"/>) must be set inside the
/// <c>AddCogiArtCommon</c> callback; the local mode changes nothing and only logs warnings. The server mode starts only when the start check
/// finds every setting in order: the public origin (<see cref="PublicOrigin"/>, https with a DNS name), the way the reverse proxy is
/// trusted (every listener a Unix domain socket, e.g. <see cref="UnixSocketPath"/>, or a private <see cref="TrustedProxyNetwork"/> over
/// TCP, never loopback), the key ring (<see cref="KeyRingPath"/>, persisted there and protected by the app's Data Protection setup) and
/// the data paths (<see cref="DataPaths"/>, each absolute and outside the app's folders; <see cref="RequiredDataPaths"/> names those that
/// must be set). In the server mode the library trusts forwarded headers only from that proxy, allows only the public host, sends HSTS
/// (<see cref="HstsMaxAgeDays"/>, <see cref="HstsIncludeSubDomains"/>, <see cref="HstsPreload"/>) and the security headers
/// (<see cref="ContentSecurityPolicy"/>, <see cref="PermissionsPolicy"/>), and refuses a write from a foreign origin (exact paths in
/// <see cref="OriginRuleExemptPaths"/> are exempt, e.g. a route that accepts only a bearer token).
/// </summary>
public sealed class KcHostingOptions
{
    public const int DefaultHstsMaxAgeDays = 365;

    public const string DefaultContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; " +
        "connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    /// <summary>The automatic policy of an app without the speech area: it denies the microphone too.</summary>
    public const string DefaultPermissionsPolicy = "microphone=(), camera=(), geolocation=()";

    /// <summary>The automatic policy of an app with the speech area on: its own page may use the microphone.</summary>
    public const string PermissionsPolicyWithMicrophone = "microphone=(self), camera=(), geolocation=()";

    public const string ModeOutsideCallbackMessage =
        "options.Hosting.Mode must be set inside the AddCogiArtCommon callback; a later Configure cannot switch the hosting mode.";

    public KcHostingMode Mode { get; set; } = KcHostingMode.Local;

    /// <summary>The public address, scheme and host only (e.g. <c>https://app.example.org</c>); required in the server mode.</summary>
    public string? PublicOrigin { get; set; }

    /// <summary>The absolute path of the Unix domain socket the library makes Kestrel listen on in the server mode; empty for none.</summary>
    public string? UnixSocketPath { get; set; }

    /// <summary>The network of a reverse proxy elsewhere (CIDR, private, at most /16 or /64); empty when the proxy uses the socket.</summary>
    public string? TrustedProxyNetwork { get; set; }

    /// <summary>The absolute folder the app persists its Data Protection key ring to; required in the server mode.</summary>
    public string? KeyRingPath { get; set; }

    /// <summary>The app's named data folders (e.g. files, upload temp); each value must be absolute in the server mode.</summary>
    public Dictionary<string, string?> DataPaths { get; set; } = new(StringComparer.Ordinal);

    /// <summary>The names of <see cref="DataPaths"/> that must be set in the server mode.</summary>
    public IReadOnlyList<string> RequiredDataPaths { get; set; } = [];

    /// <summary>Exact paths (ordinal) the Origin rule of the server mode does not check: routes that accept a bearer token only.</summary>
    public IReadOnlyList<string> OriginRuleExemptPaths { get; set; } = [];

    /// <summary>
    /// The app's own cookies that may sign a request in (session, sign-in, antiforgery): base names as given to
    /// <see cref="KcHostingCookies"/> (<c>session</c> matches <c>session</c> and <c>__Host-session</c>) or fixed full names (e.g.
    /// <c>__Host-app_webauthn</c>), matched exactly. Only these make a write without <c>Origin</c> "cookie-signed"; any other cookie
    /// (a CDN or cookie-jar cookie) is ignored. Empty: every cookie counts (fail closed).
    /// </summary>
    public IReadOnlyList<string> OriginRuleCookieNames { get; set; } = [];

    /// <summary>
    /// Origins that are not the app's own page but may write in both modes (exact, case ignored) <b>without the app's cookies</b>, e.g. a
    /// browser extension with its own bearer token (<c>chrome-extension://&lt;id&gt;</c>, <c>moz-extension://&lt;uuid&gt;</c>); they pass the
    /// Origin rule also when the fetch is labelled cross-site, but a request from them that carries one of the app's cookies
    /// (<see cref="OriginRuleCookieNames"/>; none declared: any cookie) is refused unless the origin is in <see cref="AllowedCookieOrigins"/>.
    /// <c>chrome-extension://*</c> and <c>moz-extension://*</c> accept every extension of that browser (Firefox gives each installation its
    /// own id); no other wildcard is accepted.
    /// </summary>
    public IReadOnlyList<string> AllowedOrigins { get; set; } = [];

    /// <summary>
    /// Origins that may write in both modes also <b>with the app's cookies</b> (exact, case ignored; no wildcard, the start refuses one):
    /// a page of the app on another origin that signs in by cookie, e.g. a dev server (<c>http://localhost:4300</c>) or the public name
    /// behind a TLS proxy in the local mode (<c>https://notes.example.org</c>). They need no entry in <see cref="AllowedOrigins"/>.
    /// </summary>
    public IReadOnlyList<string> AllowedCookieOrigins { get; set; } = [];

    /// <summary>
    /// Origins of a page that shows this app together with others (exact, case ignored; no wildcard). They write with the app's cookies as an
    /// entry of <see cref="AllowedCookieOrigins"/> does, on the routes marked <see cref="KcWriteKind.Ordinary"/>, except for the steps of <see cref="KcOwnPage"/>: with an entry here those need an
    /// <c>Origin</c> that is the app's own (<see cref="PublicOrigin"/> in the server mode; in the local mode the API's own origin or an entry
    /// of <see cref="AllowedCookieOrigins"/>). An origin stands in one of the lists only. A proxy in between passes <c>Origin</c> on as it
    /// came and names the app in <c>Host</c>. Empty by default: nothing changes.
    /// </summary>
    public IReadOnlyList<string> FrameOrigins { get; set; } = [];

    /// <summary>Accepts the origins of a Tauri shell (<c>tauri://localhost</c>, <c>http(s)://tauri.localhost</c>) in both modes; off by default.</summary>
    public bool AllowTauriOrigins { get; set; }

    /// <summary>
    /// Local mode: lets the API listen beyond this computer (a LAN address, <c>0.0.0.0</c>, the port settings); off by default, then such a
    /// binding stops the start. The host filter then also accepts <see cref="LanHosts"/> and the Origin rule their same-port origins; a
    /// same-port loopback origin (<c>localhost</c>, <c>127.0.0.1</c>, <c>[::1]</c>) then counts as own only on a loopback connection.
    /// </summary>
    public bool AllowLanAccess { get; set; }

    /// <summary>Local mode with <see cref="AllowLanAccess"/>: the host names and addresses LAN clients use to reach the API (no scheme, no port).</summary>
    public IReadOnlyList<string> LanHosts { get; set; } = [];

    /// <summary>
    /// Local mode: only the listed origins count as the app's own (<see cref="AllowedCookieOrigins"/>, Tauri with
    /// <see cref="AllowTauriOrigins"/>; <see cref="AllowedOrigins"/> as always without the app's cookies). The Origin rule then no longer
    /// takes a same-port origin under a local host name (loopback or LAN) as the API's own. Default off (unchanged). For an API behind a
    /// TLS proxy in the local mode (a company server): the library sees plain http there, so <c>http://&lt;public name&gt;</c> and
    /// <c>http://localhost</c> would otherwise count as own. Without an origin that may write with the app's cookies the start logs a warning.
    /// The server mode ignores it (its own origin is <see cref="PublicOrigin"/>).
    /// </summary>
    public bool ExplicitOwnOriginsOnly { get; set; }

    /// <summary>
    /// Local mode with <see cref="AllowLanAccess"/>: the local hosts are <see cref="LanHosts"/> alone, without this computer's names
    /// (<c>localhost</c>, <c>127.0.0.1</c>, <c>[::1]</c>). The host filter then refuses them (400) and the Origin rule no longer takes
    /// their origins as the API's own. Default off (unchanged). For a company server reached only by its public name. The start refuses it
    /// without LAN access or without a valid LAN host (the host list would be empty).
    /// </summary>
    public bool OmitLoopbackHosts { get; set; }

    /// <summary>Local mode: the Origin rule for writes (default on; opt out only when the app has its own rule).</summary>
    public bool LocalOriginRuleEnabled { get; set; } = true;

    /// <summary>Local mode: the host filter that accepts only this computer's names (default on; opt out only when the app has its own).</summary>
    public bool LocalHostFilteringEnabled { get; set; } = true;

    /// <summary>
    /// Local mode with the library's host filter off: writes the start warning about <c>*</c> in <c>AllowedHosts</c>
    /// (<see cref="KcHostingWarnings.AllowedHostsWildcardWarning"/>; default on). An app that logs the same warning itself sets false,
    /// so the warning has one owner and appears once. It only silences the log line; nothing is allowed or refused differently.
    /// </summary>
    public bool WarnOnWildcardAllowedHosts { get; set; } = true;

    public int HstsMaxAgeDays { get; set; } = DefaultHstsMaxAgeDays;

    /// <summary>
    /// Sends <c>includeSubDomains</c> with HSTS (default on: covers the app's own sub-hosts and is required for preload). With a public
    /// origin on the apex of a domain (<c>https://example.org</c>) it forces https on every host of that domain for a year, also on
    /// unrelated http-only hosts; such an installation switches it off.
    /// </summary>
    public bool HstsIncludeSubDomains { get; set; } = true;

    public bool HstsPreload { get; set; }

    public string ContentSecurityPolicy { get; set; } = DefaultContentSecurityPolicy;

    /// <summary>
    /// The <c>Permissions-Policy</c> header of both modes. Null (default) = automatic: <see cref="PermissionsPolicyWithMicrophone"/> when
    /// the speech area is on, else <see cref="DefaultPermissionsPolicy"/>; blank sends none; any other value is sent as it is. A
    /// <c>Permissions-Policy</c> the app sets on the answer itself always wins (never a second header).
    /// </summary>
    public string? PermissionsPolicy { get; set; }

    /// <summary>The policy the library sends; null when it sends none.</summary>
    /// <param name="speechEnabled">True when the app has the speech area on</param>
    public string? EffectivePermissionsPolicy(bool speechEnabled) => PermissionsPolicy switch
    {
        null => speechEnabled ? PermissionsPolicyWithMicrophone : DefaultPermissionsPolicy,
        var value when string.IsNullOrWhiteSpace(value) => null,
        var value => value,
    };

    public bool IsServer => Mode == KcHostingMode.Server;

    /// <summary>The public origin as a browser writes it in the <c>Origin</c> header; null when it is invalid.</summary>
    public string? NormalizedPublicOrigin => KcPublicOriginRule.Normalize(PublicOrigin);

    /// <summary>The configured data folder of that name; null when it is not set.</summary>
    /// <param name="name">A key of <see cref="DataPaths"/></param>
    public string? DataPath(string name) =>
        DataPaths.TryGetValue(name, out var path) && !string.IsNullOrWhiteSpace(path) ? path : null;
}
