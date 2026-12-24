// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>Why <see cref="SignInRoutes.Start"/> gives no attempt.</summary>
public static class SignInStartReasons
{
    public const string NotLinked = "not-linked";

    /// <summary>There is a link, but the source ended it.</summary>
    public const string LinkEnded = "link-ended";

    public const string NoRight = "no-right";

    /// <summary>The source lets this app sign in, but gives no proof for one of its sessions.</summary>
    public const string NoProof = "no-proof";

    public const string SignOutPending = "sign-out-pending";
    public const string Unreachable = "unreachable";
    public const string TooMany = "too-many";

    /// <summary>With 403 of <see cref="SignInRoutes.FreshStart"/>: a session of an emergency way gets no proof.</summary>
    public const string Restricted = "restricted";
}
