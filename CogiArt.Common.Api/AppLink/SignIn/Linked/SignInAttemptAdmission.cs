// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

public enum SignInAttemptAdmission
{
    Added = 0,
    /// <summary>The attempts were dropped by a sign-out while this one was prepared.</summary>
    Dropped = 1,
    /// <summary>All places are taken by other callers.</summary>
    Full = 2,
}
