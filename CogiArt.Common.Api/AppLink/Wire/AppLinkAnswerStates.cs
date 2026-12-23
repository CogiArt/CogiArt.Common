// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Wire;

/// <summary>The three things a sealed section answer says.</summary>
public static class AppLinkAnswerStates
{
    public const string Unchanged = "unchanged";
    public const string Content = "content";
    public const string Revoked = "revoked";
    public const string NotGranted = "notGranted";
    public const string NotOffered = "notOffered";
}
