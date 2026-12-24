// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>The tables of the shared sign-in: two at the source, three at the linked app, and one more there either way: the emergency links, or the sign-out state where the app keeps its own sessions.</summary>
public static class SignInTables
{
    public const string Approval = "app_sign_in_approval";
    public const string SignOutMark = "app_sign_in_sign_out";
    public const string Session = "app_sign_in_session";
    public const string LinkMark = "app_sign_in_link_mark";
    public const string PendingSignOff = "app_sign_in_sign_off";
    public const string EmergencyLink = "emergency_link";
    public const string OwnSignOut = "app_sign_in_own_sign_out";
}
