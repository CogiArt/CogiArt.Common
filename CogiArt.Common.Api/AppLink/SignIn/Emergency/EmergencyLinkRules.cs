// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>The fixed numbers and texts of the emergency link.</summary>
public static class EmergencyLinkRules
{
    /// <summary>The page of the app that reads the value; the value is in the fragment, so no server sees it.</summary>
    public const string PagePath = "/from-house";
    public const string Fragment = "#once=";

    public static readonly TimeSpan LinkLifetime = TimeSpan.FromMinutes(10);

    /// <summary>From the sign-in on; using the session does not lengthen it.</summary>
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(4);

    /// <summary>An unused row after its end, and a used one after it was both reported and seen.</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    /// <summary>A used row that was seen but could not be reported.</summary>
    public static readonly TimeSpan UnreportedRetention = TimeSpan.FromDays(90);

    /// <param name="returnOrigin">The origin a browser reaches the app at</param>
    /// <param name="value">The value of the link</param>
    internal static string Address(string returnOrigin, string value) => returnOrigin + PagePath + Fragment + value;
}
