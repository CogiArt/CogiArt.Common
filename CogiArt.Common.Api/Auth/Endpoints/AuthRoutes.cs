// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>The routes of the session area (the reference app's paths).</summary>
public static class AuthRoutes
{
    public const string State = "api/session";
    public const string SetupCode = "api/session/setup/code";
    public const string SetupAuthenticator = "api/session/setup/authenticator";
    public const string Setup = "api/session/setup";
    public const string Login = "api/session/login";
    public const string Logout = "api/session/logout";
    public const string Password = "api/session/password";
    public const string Events = "api/session/events";

    public const string EventsReset = "api/session/events/reset";
    public const string StepUp = "api/session/step-up";
    public const string SecondFactor = "api/session/second-factor";
    public const string TotpEnrolment = "api/session/totp/enrolment";
    public const string Totp = "api/session/totp";
    public const string TotpDisable = "api/session/totp/disable";
    public const string RecoveryCodes = "api/session/recovery-codes";
    public const string Passkeys = "api/session/passkeys";
    public const string PasskeyOptions = "api/session/passkeys/options";
    public const string PasskeyProof = "api/session/passkeys/proof";
    public const string Passkey = "api/session/passkeys/{id:guid}";
}