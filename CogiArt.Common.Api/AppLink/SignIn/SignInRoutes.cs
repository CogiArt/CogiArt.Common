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
    /// <summary>At a linked app with sessions of its own: asks for the owner's proof at the source, for the session of the request.</summary>
    public const string FreshStart = "api/app-link/sign-in/fresh/start";

    /// <summary>Anonymous at the linked app: the name of the source, for the sign-in page.</summary>
    public const string SourceName = "api/app-link/sign-in/source";

    /// <summary>
    /// At the linked app, for a full session of the owner: the other apps and the source, for the switcher in the frame. Anonymous for the
    /// framework like <see cref="FreshStart"/>, it asks for the session itself.
    /// </summary>
    public const string Apps = "api/app-link/sign-in/apps";

    /// <summary>Anonymous at the linked app: opens it once with an emergency link.</summary>
    public const string Once = "api/app-link/sign-in/once";
    public const string OnceNotices = "api/app-link/sign-in/once/notices";
    public const string OnceNoticeSeen = "api/app-link/sign-in/once/notices/{id:guid}/seen";

    public const string Approve = "api/app-link/sign-in/approve";
    /// <summary>The owner's proof at the source: demands password and code with every yes.</summary>
    public const string ApproveFresh = "api/app-link/sign-in/approve-fresh";

    /// <summary>"That was not me" at the source; needs a session, but no proof.</summary>
    public const string Refuse = "api/app-link/sign-in/refuse";

    public const string Collect = "api/app-link/sign-in/collect";
    public const string Status = "api/app-link/sign-in/status";
    public const string SignOff = "api/app-link/sign-in/sign-off";

    /// <summary>The owner's route at the source for the sign-in right of one connected app.</summary>
    public const string Right = "api/app-link/clients/{clientId:guid}/sign-in";

    public const int MaxBodyBytes = 4096;
    public const string BodyKey = "body";
    public const string BodyNotValid = "The sign-in request is not valid.";
}
