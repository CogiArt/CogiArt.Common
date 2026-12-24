// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>Why <see cref="SignInRoutes.Start"/> gives no attempt.</summary>
public static class SignInStartReasons
{
    public const string NotLinked = "not-linked";
    public const string NoRight = "no-right";
    public const string SignOutPending = "sign-out-pending";
    public const string Unreachable = "unreachable";
    public const string TooMany = "too-many";
}
