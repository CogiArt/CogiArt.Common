// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>
/// The routes of the shared sign-in. <see cref="Start"/> and <see cref="Finish"/> belong to the linked app and are anonymous,
/// <see cref="Approve"/> belongs to the source and uses the owner's session, and the other three are the source's link routes: an app
/// with its own write guard (for example a required request header) exempts exactly <see cref="Collect"/>, <see cref="Status"/> and
/// <see cref="SignOff"/>, which the linked app's server calls with the link token and without a cookie.
/// </summary>
public static class SignInRoutes
{
    public const string Start = "api/app-link/sign-in/start";
    public const string Finish = "api/app-link/sign-in/finish";
    public const string Approve = "api/app-link/sign-in/approve";
    public const string Collect = "api/app-link/sign-in/collect";
    public const string Status = "api/app-link/sign-in/status";
    public const string SignOff = "api/app-link/sign-in/sign-off";

    public const int MaxBodyBytes = 4096;
    public const string BodyKey = "body";
    public const string BodyNotValid = "The sign-in request is not valid.";
}
