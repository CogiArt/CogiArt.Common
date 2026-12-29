// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Retention;

/// <summary>The routes of the conversation retention area and the fixed texts of their refusals.</summary>
public static class ConversationRetentionRoutes
{
    public const string Retention = "api/conversation-retention";
    public const string Pending = "api/conversation-retention/pending";
    public const int MaxBodyBytes = 1024;
    public const string BodyKey = "body";
    public const string BodyNotValid = "The request is not valid.";
    public const string DaysKey = "days";
    public const string DaysNotValid = "This is none of the offered times.";
    public const string NothingWaits = "No shorter time is waiting any more, so there is nothing to take back.";
}
