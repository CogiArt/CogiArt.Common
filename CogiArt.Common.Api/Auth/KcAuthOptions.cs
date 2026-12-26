// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;

namespace CogiArt.Common.Api.Auth;

/// <summary>
/// The Auth area: the owner sign-in kit (first setup, password sign-in into a server-side session, persistent brake, flood limit, sign-in
/// log, authenticator with recovery codes, step-up). Off by default; switched on with <see cref="Enabled"/> inside the
/// <c>AddCogiArtCommon</c> callback. The app names the Data Protection purpose of the stored authenticator secret
/// (<see cref="SecretPurpose"/>) and the issuer the authenticator app shows (<see cref="TotpIssuer"/>). The cookie scheme
/// (<see cref="SchemeName"/>), the cookie base name (<see cref="CookieName"/>, <c>__Host-</c> in the server mode) and the claim that
/// carries the session id (<see cref="SessionClaimType"/>) have neutral defaults; an app that switches from its own kit keeps its names
/// so signed-in browsers stay signed in. The setup code (one-time, from a file the operator reads) is always required in the server
/// mode and in the local mode with <see cref="RequireSetupCode"/>; it then needs <see cref="SetupCodeFile"/>.
/// </summary>
public sealed class KcAuthOptions
{
    public const string DefaultSchemeName = "CogiArtCommonOwner";
    public const string DefaultCookieName = "owner_session";
    public const string DefaultSessionClaimType = "kc:sid";
    public const string DefaultSetupPagePath = "/setup";
    public const int MaxIssuerLength = 60;
    public const int DefaultStrikeBudgetPerLock = 10;
    public const int DefaultKnownAddressDays = 30;
    private const char IssuerSeparator = ':';
    private const char PathRoot = '/';

    public const string AreaNotEnabledMessage =
        "The Auth area is not enabled: set options.Auth.Enabled = true in the AddCogiArtCommon callback before mapping it.";

    public const string EnabledOutsideCallbackMessage =
        "options.Auth.Enabled must be set inside the AddCogiArtCommon callback; a later Configure cannot switch the Auth area.";

    public const string MissingSecretPurposeMessage =
        "The Auth area needs options.Auth.SecretPurpose: the Data Protection purpose the authenticator secret is stored under.";

    public const string InvalidIssuerMessage =
        "Auth TotpIssuer must be 1 to 60 characters without ':' (the name the authenticator app shows).";

    public const string InvalidNameMessage =
        "Auth SchemeName and SessionClaimType must not be blank, and CookieName must be letters, digits, '-', '_' or '.' without a __Host- or __Secure- prefix.";

    public const string InvalidNumberMessage = "Auth StrikeBudgetPerLock and KnownAddressDays must be greater than zero.";

    public const string ServerOwnerWithoutAuthenticatorMessage =
        "The server mode needs an authenticator for the existing owner, and none is set up. Set it up in the local mode first, or reset the owner and set up again with the setup link.";
    public const string HouseWithoutLinkedMessage =
        "Auth.SignInAtHouse needs the linked side of AppLink (AppLink.LinkedEnabled): otherwise nothing could ever sign in.";
    public const string HouseWithOwnProofMessage =
        "Auth.SignInAtHouse and Auth.OwnProofPerAction exclude each other: at the house this app has no password or authenticator to ask for, so its sensitive steps would stay closed for good.";
    public const string UnprotectedOwnerEndpointsMessage =
        "With the Auth area on, every owner endpoint of the library must require authorization (pin it to the Auth scheme with RequireScheme in the area's configure callback); unprotected:";
    public const string OwnerStateUnreadableMessage =
        "The owner state could not be read at start, and the server mode does not start without checking that the owner has an authenticator. Check the database connection and start again.";
    public const string InvalidSetupPagePathMessage = "Auth SetupPagePath must be an absolute path like /setup.";

    public const string SetupCodeFileMessage =
        "A setup code (server mode, or options.Auth.RequireSetupCode) needs options.Auth.SetupCodeFile: an absolute file path outside the app folder.";

    public bool Enabled { get; set; }

    /// <summary>
    /// The owner signs in at the house: this app takes no password of its own and never asks for a setup. To be set only from the
    /// environment or the installation settings; nothing of the app writes it. It is one of two marks, the other is the one in the
    /// owner row: either alone keeps the app's own door closed.
    /// </summary>
    public bool SignInAtHouse { get; set; }

    public string SchemeName { get; set; } = DefaultSchemeName;

    public string CookieName { get; set; } = DefaultCookieName;

    public string SessionClaimType { get; set; } = DefaultSessionClaimType;

    public string SecretPurpose { get; set; } = string.Empty;

    public string TotpIssuer { get; set; } = string.Empty;

    /// <summary>Local mode: requires the setup code for the first setup too (on whenever other people can reach the app).</summary>
    public bool RequireSetupCode { get; set; }

    /// <summary>The absolute file the setup code is written to (0600 on Unix); kept across restarts until the setup or 7 days.</summary>
    public string? SetupCodeFile { get; set; }

    /// <summary>The page of the app's UI the setup link points to (<c>&lt;public origin&gt;&lt;path&gt;#code=…</c>).</summary>
    public string SetupPagePath { get; set; } = DefaultSetupPagePath;

    /// <summary>
    /// Server mode: lets an owner without an authenticator sign in with the password alone (a warning at every start). Off by default: then
    /// the server mode requires the authenticator at setup and at every sign-in.
    /// </summary>
    public bool AllowPasswordOnlyInServerMode { get; set; }

    /// <summary>
    /// While the whole password way is locked (a spray), at most this many addresses get their one strike per lock; after that only
    /// addresses the owner signed in from within <see cref="KnownAddressDays"/> days may still strike. Default 10.
    /// </summary>
    public int StrikeBudgetPerLock { get; set; } = DefaultStrikeBudgetPerLock;

    /// <summary>How long the address of a successful sign-in is remembered (as a keyed hash) as the owner's. Default 30.</summary>
    public int KnownAddressDays { get; set; } = DefaultKnownAddressDays;

    /// <summary>With the MCP area on, creating an access token needs a fresh sign-in or step-up (default on).</summary>
    public bool FreshSignInForMcpTokens { get; set; } = true;

    /// <summary>
    /// Every action that otherwise needs a fresh sign-in needs an own proof instead: password and, when set up, authenticator code
    /// travel in the request they authorise (<see cref="OwnProof.OwnProofHeader"/>). A proof does not renew the sign-in time. Meant for a
    /// place whose settings count for other apps. Default off.
    /// </summary>
    public bool OwnProofPerAction { get; set; }

    /// <summary>
    /// Lets the owner confirm with a passkey in place of password and code, on the routes that take one
    /// (<see cref="KcPasskeyProof.AllowPasskeyProof"/>). The exact address of the app's own page, scheme, host and port: https with a DNS
    /// name, in the local mode also <c>http://localhost:&lt;port&gt;</c> (never an address like 127.0.0.1); in the server
    /// mode exactly <see cref="KcHostingOptions.PublicOrigin"/>. Needs <see cref="OwnProofPerAction"/> and the table of <see cref="CogiArtCommonAreas.Passkeys"/>. Null: no passkeys. The password, the
    /// authenticator, the recovery codes and the passkeys are never changed with a passkey.
    /// </summary>
    public string? PasskeyOrigin { get; set; }

    internal const string PasskeyWithoutOwnProofMessage = "Auth.PasskeyOrigin needs Auth.OwnProofPerAction: a passkey confirms one action.";

    internal const string InvalidPasskeyOriginMessage =
        "Auth.PasskeyOrigin must be the exact origin of the app's own page without a path: https with a DNS name, or in the local mode http://localhost:<port>.";

    internal const string PasskeyOriginNotPublicOriginMessage =
        "Auth.PasskeyOrigin must be Hosting.PublicOrigin in the server mode: passkeys belong to the address of the app's own page.";

    internal bool IsPasskeyOriginValid(KcHostingOptions hosting) =>
        PasskeyOrigin is null || PasskeyRules.IsOriginValid(PasskeyOrigin, hosting.IsServer);

    internal bool IsPasskeyOriginOwn(KcHostingOptions hosting) =>
        PasskeyOrigin is null || !hosting.IsServer || string.Equals(PasskeyOrigin, hosting.NormalizedPublicOrigin, StringComparison.Ordinal);

    internal const string HouseWithoutAuthMessage =
        "Auth.SignInAtHouse is set, but the Auth area is not enabled: the setting would close nothing. An app with a sign-in of its own does not use it.";

    internal const string OwnProofWithoutAuthMessage =
        "Auth.OwnProofPerAction is set, but the Auth area is not enabled: nothing could check a proof.";

    internal static bool IsIssuerValid(string? issuer) =>
        !string.IsNullOrWhiteSpace(issuer) && issuer.Length <= MaxIssuerLength && !issuer.Contains(IssuerSeparator);

    internal bool AreNamesValid() =>
        !string.IsNullOrWhiteSpace(SchemeName) && !string.IsNullOrWhiteSpace(SessionClaimType) && IsCookieNameValid(CookieName);

    internal bool AreNumbersValid() => StrikeBudgetPerLock > 0 && KnownAddressDays > 0;

    internal bool IsSetupPagePathValid() => SetupPagePath is { Length: > 0 } path && path[0] == PathRoot;

    internal bool SignsInAtHouse(OwnerAccount? owner) => SignInAtHouse || owner?.SignInAtHouse == true;

    /// <param name="hosting">The hosting options: the server mode always requires the setup code</param>
    internal bool NeedsSetupCode(KcHostingOptions hosting) => hosting.IsServer || RequireSetupCode;

    internal bool NeedsAuthenticatorAtSetup(KcHostingOptions hosting) => hosting.IsServer && !AllowPasswordOnlyInServerMode;

    /// <param name="hosting">The hosting options</param>
    internal bool IsSetupCodeFileValid(KcHostingOptions hosting) =>
        !NeedsSetupCode(hosting) || (SetupCodeFile is { } file && Path.IsPathFullyQualified(file));

    private static bool IsCookieNameValid(string? name)
    {
        try
        {
            KcHostingCookies.Name(name ?? string.Empty, KcHostingMode.Local);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}