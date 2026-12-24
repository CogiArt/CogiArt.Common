// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>The ways an app's own door can have, each tried by <see cref="SignInAppSessionsContract"/>.</summary>
public enum SignInOwnWay
{
    SignIn = 0,
    Proof = 1,
    RecoveryCode = 2,
    Setup = 3,
    Passkey = 4,
}
