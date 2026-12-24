// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>Why <see cref="SignInRoutes.Finish"/> opens no session.</summary>
public static class SignInFinishReasons
{
    /// <summary>The source gave no answer; the attempt stays, so the same finish can be sent again.</summary>
    public const string Unreachable = "unreachable";

    public const string LinkEnded = "link-ended";

    /// <summary>Everything else, on purpose without saying what: expired, unknown, used, another browser, refused.</summary>
    public const string StartAgain = "start-again";
}
