// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.AppLink.Protocol;

using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.Auth;

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// The AppLink area: settings entered in one app (the source) and pulled, sealed and read-only, by the apps linked to it. Both sides are
/// off by default and are switched on in the <c>AddCogiArtCommon</c> callback.
/// </summary>
public sealed class KcAppLinkOptions
{
    public const string DefaultTokenPrefix = "kcl_";

    public const string EnabledOutsideCallbackMessage =
        "CogiArtCommonOptions.AppLink.SourceEnabled and LinkedEnabled must be set in the AddCogiArtCommon callback.";

    public const string MissingSecretPurposeMessage =
        "The AppLink area needs CogiArtCommonOptions.AppLink.SecretPurpose, a purpose of its own for the link's stored secrets.";

    public const string SamePurposeMessage =
        "CogiArtCommonOptions.AppLink.SecretPurpose must differ from the purposes of the LLM, Auth and McpClient areas.";

    public const string InvalidTokenPrefixMessage =
        "CogiArtCommonOptions.AppLink.TokenPrefix must be a valid token prefix that differs from the MCP and the device token prefix.";

    public const string InvalidSourceAddressMessage =
        "CogiArtCommonOptions.AppLink.SourceAddress must be this app's address as linked apps reach it: https, or http to this computer.";

    public const string MissingSourceNameMessage = "CogiArtCommonOptions.AppLink.SourceName must name this app.";

    public const string MissingReaderMessage =
        "The AppLink source needs the app's ISharedAiProviderReader; register it before AddCogiArtCommon.";

    public const string BothRolesMessage =
        "An app is the source or linked, never both: switch off AppLink.SourceEnabled or AppLink.LinkedEnabled.";

    public const string SignInOnlyWithLinkedMessage =
        "AppLink.SignInOnlyEnabled and LinkedEnabled exclude each other: the linked side holds the sign-in already.";

    public const string SignInOnlyWithoutSessionsMessage =
        "AppLink.SignInOnlyEnabled needs the app's ISignInAppSessions; register it before AddCogiArtCommon.";

    public const string SignInOnlyWithoutRestrictionMessage =
        "AppLink.SignInOnlyEnabled needs the app's IAppSessionRestriction; register it before AddCogiArtCommon.";

    public const string ReportsWithoutNoticesMessage =
        "ISignInAppSessions.ReportsHouseChanges needs the app's IOwnerSecurityNotices, which tells the owner; register it.";

    public const string SignInOnlyNotEnabledMessage =
        "The sign-in-only side is off: set options.AppLink.SignInOnlyEnabled = true in the AddCogiArtCommon callback.";

    public const string FreshProofNotEnabledMessage =
        "The proof at the source is off: set options.AppLink.FreshProofEnabled = true.";

    public const string FreshProofWithoutOwnProofMessage =
        "AppLink.FreshProofEnabled needs AppLink.SourceEnabled and Auth.OwnProofPerAction: the proof is password and code, every time.";

    public const string MissingEventsMessage =
        "The AppLink source needs the app's IAppLinkEvents, which alarms the owner when an app connects; register it before AddCogiArtCommon.";

    public const string MissingAppNameMessage = "CogiArtCommonOptions.AppLink.AppName must name this app.";

    public const string LinkedWithoutLlmMessage =
        "CogiArtCommonOptions.AppLink.LinkedEnabled needs the LLM area (Llm.Enabled), the copy is written into its tables.";

    public const string InvalidIntervalMessage = "CogiArtCommonOptions.AppLink.CheckInterval must be at least one second.";

    public const string SourceNotEnabledMessage =
        "The AppLink source is off: set options.AppLink.SourceEnabled = true in the AddCogiArtCommon callback.";

    public const string LinkedNotEnabledMessage =
        "The linked side of AppLink is off: set options.AppLink.LinkedEnabled = true in the AddCogiArtCommon callback.";

    public const string InvalidReturnOriginMessage =
        "CogiArtCommonOptions.AppLink.ReturnOrigin must be the origin a browser reaches this app at: https, or http to this computer, without a path; in the server mode https.";

    /// <summary>
    /// Where the browser comes back to after the house: the origin of this app, from the installation settings. In the server mode
    /// the public origin stands in; without a value the app cannot be paired.
    /// </summary>
    public string? ReturnOrigin { get; set; }

    /// <summary>
    /// Local mode, linked side: the file <c>--emergency-link --to-file</c> writes the page of an emergency link to, in a folder of the
    /// current account and outside the app's backup. Without a value the command writes to a terminal only.
    /// </summary>
    public string? EmergencyLinkFile { get; set; }

    internal string? ReturnOriginFor(KcHostingOptions hosting) =>
        AppLinkReturnOrigin.Normalize(
            string.IsNullOrWhiteSpace(ReturnOrigin) && hosting.IsServer ? hosting.NormalizedPublicOrigin : ReturnOrigin,
            hosting.IsServer);

    internal bool IsReturnOriginValid(KcHostingOptions hosting) =>
        string.IsNullOrWhiteSpace(ReturnOrigin) || AppLinkReturnOrigin.Normalize(ReturnOrigin, hosting.IsServer) is not null;

    /// <summary>This app is a source: it hands its AI providers to linked apps.</summary>
    public bool SourceEnabled { get; set; }

    /// <summary>
    /// Source: the owner may prove password and code here for sensitive changes in a linked app that keeps its own sessions. Off, every
    /// request for such a proof is refused. Map <c>MapCogiArtCommonSignInFresh</c> with it.
    /// </summary>
    public bool FreshProofEnabled { get; set; }

    /// <summary>This app can be linked to a source and pull its AI providers.</summary>
    public bool LinkedEnabled { get; set; }

    /// <summary>
    /// This app takes nothing but the sign-in from a source and keeps its own sessions (<see cref="ISignInAppSessions"/>). It may be
    /// a source itself, and it counts neither as connected nor as linked for the settings. With this on, the start requires an
    /// <see cref="IAppSessionRestriction"/>; an app with sessions of its own that leaves this and the Auth area off registers one itself.
    /// </summary>
    public bool SignInOnlyEnabled { get; set; }

    /// <summary>The Data Protection purpose of the link's secrets (code secret, link key, token).</summary>
    public string SecretPurpose { get; set; } = string.Empty;

    public string TokenPrefix { get; set; } = DefaultTokenPrefix;

    /// <summary>Source: the address linked apps reach this app at. It is put into the link code, never taken from a request.</summary>
    public string SourceAddress { get; set; } = string.Empty;

    /// <summary>Source: the name a linked app shows ("managed in …").</summary>
    public string SourceName { get; set; } = string.Empty;

    /// <summary>
    /// Source: the role of each connected app by its name (upper and lower case count as the same), for the icon the switcher of the
    /// other apps shows. It is display only and grants nothing; an app that is not named here gets a neutral sign.
    /// </summary>
    public IDictionary<string, string> AppRoles { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Linked side: the name this app gives at the source.</summary>
    public string AppName { get; set; } = string.Empty;

    /// <summary>Linked side: how often the copy is checked after the start.</summary>
    public TimeSpan CheckInterval { get; set; } = AppLinkLimits.DefaultCheckInterval;

    internal bool HasSourceAddress => AppLinkAddressRule.Normalize(SourceAddress) is not null;
}
