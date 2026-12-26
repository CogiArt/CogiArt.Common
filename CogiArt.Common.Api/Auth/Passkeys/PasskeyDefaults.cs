// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Passkeys;

/// <summary>
/// The numbers of the owner's passkeys: a challenge waits at most <see cref="ChallengeMinutes"/> minutes and is used once; at most
/// <see cref="MaxPendingChallenges"/> wait at the same time (a new one drops the oldest). The owner keeps at most
/// <see cref="MaxPasskeys"/> passkeys, each with a name of at most <see cref="NameMaxLength"/> characters. A credential id is at most
/// <see cref="CredentialIdMaxBytes"/> bytes (WebAuthn level 3). The hash of a content is <see cref="BodyHashLength"/> characters of
/// base64url; a request confirmed with a passkey carries at most <see cref="MaxBodyBytes"/> bytes.
/// </summary>
public static class PasskeyDefaults
{
    public const int ChallengeMinutes = 2;
    public const int MaxPendingChallenges = 64;
    public const int ChallengeIdBytes = 32;
    public const int MaxPasskeys = 20;
    public const int NameMaxLength = 64;
    public const int CredentialIdMaxBytes = 1023;
    public const int PublicKeyMaxBytes = 2048;
    public const int UserHandleBytes = 32;
    public const int BodyHashLength = 43;
    public const int MethodMaxLength = 10;
    public const int PathMaxLength = 2048;
    public const int MaxBodyBytes = 1024 * 1024;
}
