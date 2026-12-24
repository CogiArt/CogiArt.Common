// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace CogiArt.Common.Api.Mcp;

/// <summary>
/// The MCP area: access for external AI tools through one MCP route with tokens the owner creates and revokes. Off by default; switched
/// on with <see cref="Enabled"/> inside the <c>AddCogiArtCommon</c> callback. The app names the token prefix (<see cref="TokenPrefix"/>,
/// lower case, ending in <c>_</c>, e.g. <c>myapp_mcp_</c>) and the server name it reports (<see cref="ServerName"/>); the library
/// names no app. Tokens live <see cref="TokenLifetimeDays"/> days (never longer than <see cref="MaxTokenLifetimeDays"/>), at most <see cref="MaxActiveTokensPerOwner"/> per owner are active,
/// their last use is written at most once per <see cref="LastUsedWriteIntervalSeconds"/>. The route (<see cref="Route"/>, default
/// <c>/mcp</c>) takes bodies up to <see cref="MaxRequestBodyBytes"/>; <see cref="OriginMode"/> and <see cref="AllowedOrigins"/> decide
/// about browser origins. <see cref="Scopes"/> are app-defined words a token may carry (e.g. what it may see); the app's tools read
/// them. <see cref="Limits"/> holds the brakes.
/// </summary>
public sealed partial class KcMcpOptions
{
    public const int DefaultTokenLifetimeDays = 90;
    public const int MaxTokenLifetimeDays = 365;
    public const int DefaultMaxActiveTokensPerOwner = 10;
    public const int DefaultLastUsedWriteIntervalSeconds = 60;
    public const int DefaultMaxRequestBodyBytes = 64 * 1024;
    public const int DefaultTokenRetentionDays = 30;
    public const int MaxUntrustedContentNoticeLength = 1000;
    public const int MaxServerVersionLength = McpClient.McpClientFieldLimits.ServerVersionLength;

    public const string AreaNotEnabledMessage =
        "The MCP area is not enabled: set options.Mcp.Enabled = true in the AddCogiArtCommon callback before mapping it.";

    public const string EnabledOutsideCallbackMessage =
        "options.Mcp.Enabled must be set inside the AddCogiArtCommon callback; a later Configure cannot switch the MCP area.";

    public const string InvalidTokenPrefixMessage =
        "MCP TokenPrefix must be lower-case letters, digits and underscores, start with a letter, end with '_' and be 3 to 32 characters.";

    public const string InvalidServerNameMessage =
        "MCP ServerName must be 1 to 100 lower-case letters, digits, '.', '_' or '-', starting with a letter or digit.";

    public const string InvalidServerVersionMessage =
        "MCP ServerVersion must be null (the app's entry assembly version) or 1 to 50 visible ASCII characters without spaces, e.g. 1.4.0+3f2a.";

    public const string MissingServerVersionMessage =
        "The MCP server version cannot be read from the app's entry assembly: set options.Mcp.ServerVersion to the app's own version.";

    public const string InvalidRouteMessage =
        "MCP Route must be an absolute path like /mcp (lower case, no trailing slash, no query).";

    public const string InvalidNumberMessage =
        "MCP TokenLifetimeDays (1-365), MaxActiveTokensPerOwner, LastUsedWriteIntervalSeconds, MaxRequestBodyBytes, TokenRetentionDays and every limit must be greater than zero, and Limits.MaxResultChars between 8000 and 60000.";

    public const string InvalidOriginMessage =
        "MCP AllowedOrigins must be origins like https://host or https://host:port (no path, no query, no trailing slash).";

    public const string InvalidScopeMessage =
        "MCP Scopes must be distinct lower-case words (letters, digits, '-', at most 50 characters), DefaultScope must be null or one of " +
        "them, and ConfirmScopes must be distinct declared scopes other than DefaultScope.";

    public const string AppPartnersElsewhereMessage =
        "MCP AppPartners in the server mode need ServerAccess = ThisMachine or Closed: a setup issues tokens only for apps of the same server.";

    public const string InvalidAppPartnerMessage =
        "MCP AppPartners must have distinct keys (a lower-case letter, then up to 11 letters or digits), a label of 1 to 60 characters " +
        "without control or format characters, and a declared scope that needs no confirmation (null only when no scopes are declared).";

    public const string InconsistentLimitsMessage =
        "MCP limits must nest: CallsPerToken <= CallsPerOwner < CallsGlobal and JobsPerToken <= JobsPerOwner < JobsPerProcess, so one " +
        "owner can never fill the global call window or every job slot.";

    public const string SingleOwnerNotConfirmedMessage =
        "The MCP area is on with the library's default ICurrentOwnerId (every caller is owner 1): register the app's own ICurrentOwnerId " +
        "before AddCogiArtCommon, or confirm an installation with one owner with options.Mcp.SingleOwner = true.";

    public const string InvalidUntrustedContentNoticeMessage =
        "MCP UntrustedContentNotice must not be blank and at most 1000 characters (it stands before the data of every tool result).";

    public const string DefaultRoute = "/mcp";

    public bool Enabled { get; set; }

    /// <summary>
    /// Confirms an installation with exactly one owner: only then does the MCP area start with the library's default
    /// <c>ICurrentOwnerId</c> (<c>SingleOwnerId</c>, every caller is owner 1). An app with several users registers its own
    /// <c>ICurrentOwnerId</c> before <c>AddCogiArtCommon</c> instead; without either the start fails.
    /// </summary>
    public bool SingleOwner { get; set; }

    public string TokenPrefix { get; set; } = string.Empty;

    public string ServerName { get; set; } = string.Empty;

    /// <summary>
    /// The version the MCP server reports to clients (<c>serverInfo.version</c>): the app's own version, so a client sees an app update
    /// (the library's McpClient shows "updated x → y"). Null (default) = the entry assembly's informational version, else its assembly
    /// version, cut to <see cref="MaxServerVersionLength"/>; never the library's version. Set explicitly: 1 to
    /// <see cref="MaxServerVersionLength"/> visible ASCII characters without spaces.
    /// </summary>
    public string? ServerVersion { get; set; }

    /// <summary>Optional instructions the server gives a connecting tool (English, fixed text of the app).</summary>
    public string? ServerInstructions { get; set; }

    /// <summary>
    /// The notice in the frame around every successful tool result, telling the AI tool that the data is stored content, not
    /// instructions. Default <see cref="Tools.McpToolTexts.UntrustedContentNotice"/> (English); an app words it for its own data. Not
    /// blank, at most <see cref="MaxUntrustedContentNoticeLength"/> characters (it counts against the result cap).
    /// </summary>
    public string UntrustedContentNotice { get; set; } = Tools.McpToolTexts.UntrustedContentNotice;

    public string Route { get; set; } = DefaultRoute;

    /// <summary>Who reaches the route in the server mode; see <see cref="McpServerAccess"/>.</summary>
    public McpServerAccess ServerAccess { get; set; } = McpServerAccess.AsRouted;

    public int TokenLifetimeDays { get; set; } = DefaultTokenLifetimeDays;

    public int MaxActiveTokensPerOwner { get; set; } = DefaultMaxActiveTokensPerOwner;

    public int LastUsedWriteIntervalSeconds { get; set; } = DefaultLastUsedWriteIntervalSeconds;

    public int MaxRequestBodyBytes { get; set; } = DefaultMaxRequestBodyBytes;

    /// <summary>
    /// Days a revoked or expired token stays in the table (and in the owner's list) after its revocation or expiry; then a background
    /// cleanup deletes it. Default 30.
    /// </summary>
    public int TokenRetentionDays { get; set; } = DefaultTokenRetentionDays;

    public McpOriginMode OriginMode { get; set; } = McpOriginMode.RefuseAny;

    public IReadOnlyList<string> AllowedOrigins { get; set; } = [];

    public IReadOnlyList<string> Scopes { get; set; } = [];

    public string? DefaultScope { get; set; }

    /// <summary>
    /// Scopes a token gets only with the owner's explicit confirmation (for example a scope that lets the tool see real names): creating
    /// such a token needs <c>confirmed: true</c> in the request (else 400 with the key <c>Confirmation</c>), and the token card asks for
    /// it with a checkbox and marks such tokens in its list. Each must be one of <see cref="Scopes"/> and not <see cref="DefaultScope"/>.
    /// Empty (default): no scope needs a confirmation.
    /// </summary>
    public IReadOnlyList<string> ConfirmScopes { get; set; } = [];

    /// <summary>The other apps a setup may issue a token for with <see cref="Tokens.KcAppTokenCommandLine"/>. Empty (default): none.</summary>
    public IReadOnlyList<KcMcpAppPartner> AppPartners { get; set; } = [];

    public KcMcpLimits Limits { get; set; } = new();

    internal static bool IsTokenPrefixValid(string? prefix) => prefix is not null && TokenPrefixPattern().IsMatch(prefix);

    internal static bool IsServerNameValid(string? name) => name is not null && ServerNamePattern().IsMatch(name);

    internal static bool IsServerVersionValid(string? version) => version is null || ServerVersionPattern().IsMatch(version);

    internal static bool IsRouteValid(string? route) => route is not null && RoutePattern().IsMatch(route);

    internal bool AreNumbersValid() =>
        TokenLifetimeDays is > 0 and <= MaxTokenLifetimeDays && MaxActiveTokensPerOwner > 0 && LastUsedWriteIntervalSeconds > 0 && MaxRequestBodyBytes > 0 && TokenRetentionDays > 0
        && Limits is not null && Limits.AreValid();

    internal bool IsUntrustedContentNoticeValid() =>
        !string.IsNullOrWhiteSpace(UntrustedContentNotice) && UntrustedContentNotice.Length <= MaxUntrustedContentNoticeLength;

    internal bool AreLimitsConsistent() => Limits is null || Limits.AreConsistent();

    internal bool AreOriginsValid() =>
        AllowedOrigins is not null && AllowedOrigins.All(origin =>
            origin is not null
            && Uri.TryCreate(origin, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            && string.Equals(uri.GetLeftPart(UriPartial.Authority), origin, StringComparison.OrdinalIgnoreCase));

    internal bool AreScopesValid() =>
        Scopes is not null
        && Scopes.All(scope => scope is not null && ScopePattern().IsMatch(scope))
        && Scopes.Distinct(StringComparer.Ordinal).Count() == Scopes.Count
        && (DefaultScope is null || Scopes.Contains(DefaultScope, StringComparer.Ordinal))
        && ConfirmScopes is not null
        && ConfirmScopes.All(scope => scope is not null && Scopes.Contains(scope, StringComparer.Ordinal)
            && !string.Equals(scope, DefaultScope, StringComparison.Ordinal))
        && ConfirmScopes.Distinct(StringComparer.Ordinal).Count() == ConfirmScopes.Count;

    internal bool AreAppPartnersValid() =>
        AppPartners is not null
        && AppPartners.All(partner => partner is not null
            && McpClient.Service.McpClientInputRules.IsKeyValid(partner.App)
            && Tokens.McpTokenService.IsLabelValid(partner.Label)
            && (partner.Scope is null
                ? Scopes is { Count: 0 }
                : Scopes is not null && Scopes.Contains(partner.Scope, StringComparer.Ordinal) && !NeedsConfirmation(partner.Scope)))
        && AppPartners.Select(partner => partner.App).Distinct(StringComparer.Ordinal).Count() == AppPartners.Count;

    internal bool NeedsConfirmation(string? scope) => scope is not null && ConfirmScopes.Contains(scope, StringComparer.Ordinal);

    [GeneratedRegex(@"^[a-z][a-z0-9_]{1,30}_\z", RegexOptions.CultureInvariant)]
    private static partial Regex TokenPrefixPattern();

    [GeneratedRegex(@"^[a-z0-9][a-z0-9._-]{0,99}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ServerNamePattern();

    [GeneratedRegex(@"^[\x21-\x7E]{1,50}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ServerVersionPattern();

    [GeneratedRegex(@"^(/[a-z0-9][a-z0-9_-]{0,62})+\z", RegexOptions.CultureInvariant)]
    private static partial Regex RoutePattern();

    [GeneratedRegex(@"^[a-z][a-z0-9-]{0,49}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ScopePattern();
}
