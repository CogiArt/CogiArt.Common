// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>
/// The default limits of the sign-in: how long an attempt and a yes live, how often the linked app asks for the status, how long a
/// session keeps working while the source cannot be reached, how many attempts may be open at once, in all and per caller address, how many requests for a proof one link may have
/// announced and how soon the owner's refusals pause it, and the largest request text and
/// answer body.
/// </summary>
public static class SignInLimits
{
    public const int MaxOpenAttempts = 10;
    public const int MaxOpenAttemptsPerAddress = 3;
    public const int MaxAnnouncementsPerLink = 3;
    public const int RefusalsUntilPause = 2;
    public const int MaxRequestLength = 160;
    public const int MaxAnswerBytes = 2048;

    public static readonly TimeSpan AttemptLifetime = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan ApprovalLifetime = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan RefusalWindow = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan RefusalPause = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan StatusInterval = TimeSpan.FromSeconds(60);
    /// <summary>How often an app with sessions of its own asks in the background; a multiple of <see cref="StatusInterval"/>.</summary>
    public static readonly TimeSpan HouseQuestionInterval = TimeSpan.FromMinutes(5);

    /// <summary>How long the background question stays unanswered until the owner is told.</summary>
    public static readonly TimeSpan HouseSilence = TimeSpan.FromHours(1);

    /// <summary>At most one notice of changed credentials goes out in this time; further changes make one notice after it.</summary>
    public static readonly TimeSpan HouseChangePause = TimeSpan.FromHours(1);

    public static readonly TimeSpan OfflineGrace = TimeSpan.FromHours(48);
    public static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(5);

    /// <param name="sinceUtc">The start of the window</param>
    /// <param name="nowUtc">The moment asked about, from the same clock</param>
    /// <param name="limit">The length of the window</param>
    /// <returns>True before the end of the window; false at its end and, after a clock was turned back, before its start</returns>
    public static bool IsWithin(DateTime sinceUtc, DateTime nowUtc, TimeSpan limit)
    {
        var elapsed = nowUtc - sinceUtc;
        return elapsed >= TimeSpan.Zero && elapsed < limit;
    }
}
