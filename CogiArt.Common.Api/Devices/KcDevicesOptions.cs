// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.Hosting;

namespace CogiArt.Common.Api.Devices;

/// <summary>
/// The Devices area: the owner pairs a client (a desktop shell, a browser extension) once with a one-time code from the settings, the
/// client receives a device token and uses it on the app's own device routes, the owner lists, renames and revokes devices. Off by
/// default; switched on with <see cref="Enabled"/> inside the <c>AddCogiArtCommon</c> callback, and only together with the Auth area (the
/// code needs a fresh, unrestricted owner session). The app names the token prefix (<see cref="TokenPrefix"/>, never the MCP prefix),
/// the scopes a device may hold (<see cref="Scopes"/>, at least one; <see cref="DefaultScope"/> one of them) and optionally the link
/// scheme of its client (<see cref="LinkScheme"/>, e.g. <c>myapp</c> for <c>myapp://pair?server=…&amp;code=…</c>); the library names no
/// app. A code lives <see cref="PairingCodeLifetimeMinutes"/> minutes and burns after <see cref="MaxPairingFailures"/> wrong tries (every
/// wrong try counts on every waiting code); after a wrong try, every try from any address is refused for
/// <see cref="GlobalPairingFailureIntervalMilliseconds"/> before any code counts, so a flood cannot burn codes faster than that; at
/// most <see cref="MaxActiveDevices"/> devices per owner are active; a device expires after <see cref="IdleExpiryDays"/> days without use
/// and <see cref="MaxLifetimeDays"/> after pairing (365 by default and at most); its last use is written at most once per
/// <see cref="LastUsedWriteIntervalSeconds"/>; revoked and expired devices are deleted after <see cref="RetentionDays"/>, audit rows after
/// <see cref="EventRetentionDays"/>. <see cref="OriginMode"/> and <see cref="AllowedOrigins"/> decide about browser origins;
/// <see cref="Brake"/> holds the pre-auth brake of the device token.
/// </summary>
public sealed partial class KcDevicesOptions
{
    public const int DefaultPairingCodeLifetimeMinutes = 10;
    public const int MaxPairingCodeLifetimeMinutes = 30;
    public const int DefaultMaxPairingFailures = 50;
    public const int MaxMaxPairingFailures = 100;
    public const int DefaultGlobalPairingFailureIntervalMilliseconds = 1000;
    public const int MaxGlobalPairingFailureIntervalMilliseconds = 60_000;
    public const int DefaultMaxActiveDevices = 10;
    public const int DefaultIdleExpiryDays = 90;
    public const int MaxIdleExpiryDays = 365;
    public const int DefaultMaxLifetimeDays = 365;
    public const int MaxMaxLifetimeDays = 365;
    public const int DefaultLastUsedWriteIntervalSeconds = 300;
    public const int DefaultRetentionDays = 30;
    public const int DefaultEventRetentionDays = 180;

    public const string AreaNotEnabledMessage =
        "The Devices area is not enabled: set options.Devices.Enabled = true in the AddCogiArtCommon callback before mapping it.";
    public const string EnabledOutsideCallbackMessage =
        "options.Devices.Enabled must be set inside the AddCogiArtCommon callback; a later Configure cannot switch the Devices area.";
    public const string WithoutAuthMessage =
        "The Devices area needs the Auth area (fresh sign-in, recovery restriction, the session a pairing code is bound to, the brake): " +
        "set options.Auth.Enabled = true in the AddCogiArtCommon callback.";
    public const string InvalidTokenPrefixMessage =
        "Devices TokenPrefix must be lower-case letters, digits and underscores, start with a letter, end with '_' and be 3 to 32 characters.";
    public const string SamePrefixAsMcpMessage =
        "Devices TokenPrefix must differ from the MCP TokenPrefix, so a token always tells which area it belongs to.";
    public const string InvalidScopeMessage =
        "Devices Scopes must hold at least one distinct lower-case word (letters, digits, '-', '_', at most 50 characters) and DefaultScope must be one of them.";
    public const string InvalidLinkSchemeMessage =
        "Devices LinkScheme must be null or a lower-case URL scheme of 2 to 32 characters (letters, digits, '+', '-', '.') that is not a web, file or script scheme.";
    public const string InvalidOriginMessage =
        "Devices AllowedOrigins must be origins like https://host or chrome-extension://id, or the wildcards chrome-extension://* and moz-extension://*.";
    public const string InvalidNumberMessage =
        "Devices PairingCodeLifetimeMinutes (1-30), MaxPairingFailures (1-100), GlobalPairingFailureIntervalMilliseconds (1-60000), MaxActiveDevices, IdleExpiryDays (1-365), MaxLifetimeDays (1-365), " +
        "LastUsedWriteIntervalSeconds, RetentionDays, EventRetentionDays and every brake number must be greater than zero.";

    private static readonly string[] RefusedLinkSchemes =
        ["http", "https", "file", "javascript", "data", "ws", "wss", "mailto", "about", "blob", "ftp", "vbscript"];

    public bool Enabled { get; set; }

    public string TokenPrefix { get; set; } = string.Empty;

    public IReadOnlyList<string> Scopes { get; set; } = [];

    public string? DefaultScope { get; set; }

    public string? LinkScheme { get; set; }

    public int PairingCodeLifetimeMinutes { get; set; } = DefaultPairingCodeLifetimeMinutes;

    public int MaxPairingFailures { get; set; } = DefaultMaxPairingFailures;

    public int MaxActiveDevices { get; set; } = DefaultMaxActiveDevices;

    public int IdleExpiryDays { get; set; } = DefaultIdleExpiryDays;

    public int MaxLifetimeDays { get; set; } = DefaultMaxLifetimeDays;

    public int LastUsedWriteIntervalSeconds { get; set; } = DefaultLastUsedWriteIntervalSeconds;

    public int GlobalPairingFailureIntervalMilliseconds { get; set; } = DefaultGlobalPairingFailureIntervalMilliseconds;

    public int RetentionDays { get; set; } = DefaultRetentionDays;

    public int EventRetentionDays { get; set; } = DefaultEventRetentionDays;

    public DeviceOriginMode OriginMode { get; set; } = DeviceOriginMode.RefuseAny;

    public IReadOnlyList<string> AllowedOrigins { get; set; } = [];

    public KcDevicesBrakeOptions Brake { get; set; } = new();

    internal static bool IsTokenPrefixValid(string? prefix) => prefix is not null && TokenPrefixPattern().IsMatch(prefix);

    internal bool AreScopesValid() =>
        Scopes is not null
        && Scopes.Count > 0
        && Scopes.All(scope => scope is not null && ScopePattern().IsMatch(scope))
        && Scopes.Distinct(StringComparer.Ordinal).Count() == Scopes.Count
        && DefaultScope is not null
        && Scopes.Contains(DefaultScope, StringComparer.Ordinal);

    internal bool IsLinkSchemeValid() =>
        LinkScheme is null || (LinkSchemePattern().IsMatch(LinkScheme) && !RefusedLinkSchemes.Contains(LinkScheme, StringComparer.Ordinal));

    internal bool AreOriginsValid() => AllowedOrigins is not null && AllowedOrigins.All(KcAllowedOrigins.IsValidEntry);

    internal bool AreNumbersValid() =>
        PairingCodeLifetimeMinutes is > 0 and <= MaxPairingCodeLifetimeMinutes
        && MaxPairingFailures is > 0 and <= MaxMaxPairingFailures
        && MaxActiveDevices > 0
        && IdleExpiryDays is > 0 and <= MaxIdleExpiryDays
        && MaxLifetimeDays is > 0 and <= MaxMaxLifetimeDays
        && LastUsedWriteIntervalSeconds > 0
        && GlobalPairingFailureIntervalMilliseconds is > 0 and <= MaxGlobalPairingFailureIntervalMilliseconds
        && RetentionDays > 0
        && EventRetentionDays > 0
        && Brake is not null && Brake.AreValid();

    [GeneratedRegex(@"^[a-z][a-z0-9_]{1,30}_\z", RegexOptions.CultureInvariant)]
    private static partial Regex TokenPrefixPattern();

    [GeneratedRegex(@"^[a-z][a-z0-9_-]{0,49}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ScopePattern();

    [GeneratedRegex(@"^[a-z][a-z0-9+.-]{1,31}\z", RegexOptions.CultureInvariant)]
    private static partial Regex LinkSchemePattern();
}
