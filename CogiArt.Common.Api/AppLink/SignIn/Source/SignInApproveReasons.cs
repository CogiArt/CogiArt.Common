// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>Why <see cref="SignInRoutes.Approve"/> refuses, for the source's own page.</summary>
public static class SignInApproveReasons
{
    /// <summary>The request does not say from where it was asked: the client shell is too old.</summary>
    public const string UpdateShell = "update-shell";

    /// <summary>The link was made without a return origin.</summary>
    public const string NoReturnOrigin = "no-return-origin";

    /// <summary>The window that asks is not the one of the connected app.</summary>
    public const string WrongApp = "wrong-app";

    public const string NotAllowed = "not-allowed";
}
