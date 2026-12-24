// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.OwnerNotices;

/// <summary>The routes of the owner notices.</summary>
public static class OwnerNoticeRoutes
{
    public const string Notices = "api/session/notices";
    public const string Seen = "api/session/notices/seen";
    public const int MaxSeenBodyBytes = 8192;
    public const string BodyKey = "body";
    public const string BodyNotValid = "The list of seen notices is not valid.";
}
