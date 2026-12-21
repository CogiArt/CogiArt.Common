// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth;

/// <summary>
/// Column lengths of the Auth tables, the reference app's values: a password hash (also of a recovery code), the protected authenticator
/// secret, the hex SHA-256 of a session id, a client address (an IPv6 text at most), a brake key and the
/// longest authenticator or recovery code input.
/// </summary>
public static class AuthFieldLimits
{
    public const int PasswordHashLength = 500;
    public const int ProtectedSecretLength = 4000;
    public const int SessionTokenHashLength = 64;
    public const int IpAddressLength = 45;
    public const int ThrottleKeyLength = 100;
    public const int SecondFactorInputLength = 64;
}