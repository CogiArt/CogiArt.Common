// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>What the source's server answers its own page.</summary>
public static class SignInApproveStatuses
{
    public const string Done = "done";
    public const string SignedOut = "signed-out";
    public const string Refused = "refused";
}
