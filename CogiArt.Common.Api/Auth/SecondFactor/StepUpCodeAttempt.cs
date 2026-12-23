// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;

namespace CogiArt.Common.Api.Auth.SecondFactor;

/// <summary>
/// One protected change of a signed-in session checked under the step-up brake of the session. The string form names the kind only.
/// </summary>
/// <param name="SessionId">The session of the request; its step-up counter is the brake</param>
/// <param name="Device">The device and address, for the sign-in log</param>
/// <param name="Kind">The sign-in log kind of a refused attempt</param>
/// <param name="Code">The typed authenticator code</param>
/// <param name="CodeNeeded">False only for a step-up of an owner without an authenticator (the password alone)</param>
/// <param name="OtherSecretRight">An extra check after the brake and before the code, such as the password of a step-up</param>
/// <param name="Derived">The session was opened by the shared sign-in: a new one costs nothing, so its attempts also share one brake</param>
public sealed record StepUpCodeAttempt(
    Guid SessionId, SignInDevice Device, SignInEventKind Kind, string? Code, bool CodeNeeded = true, Func<bool>? OtherSecretRight = null, bool Derived = false)
{
    public override string ToString() => $"{nameof(StepUpCodeAttempt)} {Kind}";
}