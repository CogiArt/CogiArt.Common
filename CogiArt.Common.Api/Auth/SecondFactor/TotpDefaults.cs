// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.SecondFactor;

/// <summary>
/// The fixed numbers of the authenticator code (RFC 6238 with HMAC-SHA-1, the reference app's values): <see cref="Digits"/> digits, a new
/// code every <see cref="StepSeconds"/> seconds, accepted <see cref="AllowedDriftSteps"/> step before and after the server's step, a secret
/// of <see cref="SecretBytes"/> random bytes (shown Base32). A set-up that waits for its confirming code lives
/// <see cref="PendingEnrolmentMinutes"/> minutes and allows <see cref="PendingEnrolmentMaxAttempts"/> codes. A typed code is at most
/// <see cref="InputLength"/> characters before spaces are removed.
/// </summary>
public static class TotpDefaults
{
    public const int Digits = 6;
    public const int StepSeconds = 30;
    public const int AllowedDriftSteps = 1;
    public const int SecretBytes = 20;
    public const int PendingEnrolmentMinutes = 10;
    public const int PendingEnrolmentMaxAttempts = 5;
    public const int InputLength = 16;
    public const int EnrolmentIdBytes = 16;
    public const string AccountName = "owner";
}