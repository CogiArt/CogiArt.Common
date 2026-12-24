// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>
/// The answer of <c>GET api/session</c>: whether the owner must set up, sign in or is signed in, and what the forms need.
/// </summary>
/// <param name="State">One of <see cref="SessionStates"/></param>
/// <param name="PasswordMinLength">The shortest password</param>
/// <param name="PasswordMaxLength">The longest password</param>
/// <param name="SetupCodeRequired">True while no owner exists and the setup needs the one-time code</param>
/// <param name="SecondFactorRequired">True when the sign-in (or the setup in the server mode) needs an authenticator code</param>
/// <param name="PasskeysEnabled">True when passkeys can be used (not yet offered by the library)</param>
/// <param name="RecoveryRestricted">Named only when true: the session was opened with a recovery code and is refused lasting changes</param>
/// <param name="ServerMode">True in the server mode</param>
/// <param name="SignedInVia">One of <see cref="SessionSignInWays"/> while signed in, else null</param>
public sealed record SessionStateSummary(
    string State,
    int PasswordMinLength,
    int PasswordMaxLength,
    bool SetupCodeRequired,
    bool SecondFactorRequired,
    bool PasskeysEnabled,
    bool ServerMode,
    string? SignedInVia = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool RecoveryRestricted = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool SignInAtHouse = false);