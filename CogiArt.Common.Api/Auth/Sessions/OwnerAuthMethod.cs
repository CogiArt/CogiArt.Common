// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Sessions;

/// <summary>
/// How a session was signed in: the password alone, the password with an authenticator code, the password with a recovery code, or a
/// passkey. Stored as a small integer with the reference app's numbers: append new values at the end, never renumber.
/// </summary>
public enum OwnerAuthMethod : short
{
    Password = 0,
    PasswordTotp = 1,
    PasswordRecoveryCode = 2,
    Passkey = 3,
}