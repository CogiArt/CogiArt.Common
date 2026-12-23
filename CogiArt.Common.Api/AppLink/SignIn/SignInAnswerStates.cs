// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>The three things a sealed sign-in answer says.</summary>
public static class SignInAnswerStates
{
    public const string Alive = "alive";
    public const string Ended = "ended";
    public const string Revoked = "revoked";
}
