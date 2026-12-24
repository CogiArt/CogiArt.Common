// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Sessions;

/// <summary>
/// The fixed numbers of the server-side owner sessions (the reference app's values): a session ends after <see cref="IdleHours"/> hours
/// without a request and in any case <see cref="AbsoluteDays"/> days after the sign-in; a sign-in or step-up counts as fresh for
/// <see cref="FreshMinutes"/> minutes; the last use is written at most once per <see cref="TouchIntervalSeconds"/> seconds; at most
/// <see cref="MaxActive"/> sessions are active (the longest unused one gives way); ended rows are deleted <see cref="RetentionDays"/> days
/// after they ended; the cookie carries <see cref="TokenRandomBytes"/> random bytes; at most <see cref="UserAgentScanLength"/> characters
/// of a User-Agent are looked at.
/// </summary>
public static class OwnerSessionDefaults
{
    public const int IdleHours = 48;
    public const int AbsoluteDays = 7;
    public const int FreshMinutes = 15;
    public const int TouchIntervalSeconds = 60;
    public const int MaxActive = 10;
    public const int RetentionDays = 30;
    public const int TokenRandomBytes = 32;
    public const int UserAgentScanLength = 512;

    /// <summary>How far a sign-in may lie ahead of the clock that asks; further ahead it is not fresh.</summary>
    public const int FreshAheadSeconds = 60;

    /// <param name="authenticatedUtc">The last real sign-in or step-up of a session</param>
    /// <param name="nowUtc">The moment the freshness is taken at</param>
    public static bool IsFresh(DateTime authenticatedUtc, DateTime nowUtc)
    {
        var elapsed = nowUtc - authenticatedUtc;
        return elapsed >= -TimeSpan.FromSeconds(FreshAheadSeconds) && elapsed <= TimeSpan.FromMinutes(FreshMinutes);
    }
}