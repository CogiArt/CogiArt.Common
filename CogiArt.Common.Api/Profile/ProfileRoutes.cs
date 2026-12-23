// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Profile;

/// <summary>The routes of the profile area.</summary>
public static class ProfileRoutes
{
    public const string Profile = "api/profile";
    public const string Name = "api/profile/name";
    public const string Picture = "api/profile/picture";
    public const int MaxNameBodyBytes = 4096;
    public const string BodyKey = "body";
    public const string BodyNotValid = "The profile request is not valid.";
    public const string PictureKey = "picture";
    public const string PictureNotValid = "The picture must be a JPEG within the size limits.";
}
