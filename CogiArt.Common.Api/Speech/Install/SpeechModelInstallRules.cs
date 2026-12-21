// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Install;

/// <summary>
/// How the library installs the models of the local speech service by itself. One installation call may take
/// <see cref="InstallTimeoutMinutes"/> minutes (the service downloads, checks and unpacks the model while the call is open; its own
/// download limit is 30 minutes, and a second caller waits for a running installation of the same model). After a failure the next
/// pass waits <see cref="FirstRetrySeconds"/> seconds, <see cref="RetryGrowthFactor"/> times as long after each further failure, at
/// most <see cref="MaxRetrySeconds"/>; with speech switched off the library looks again after <see cref="RecheckWhileOffSeconds"/>
/// seconds, and while the service says a model is being installed after <see cref="RecheckWhileInProgressSeconds"/> seconds.
/// </summary>
public static class SpeechModelInstallRules
{
    public const int InstallTimeoutMinutes = 45;
    public const int FirstRetrySeconds = 30;
    public const int MaxRetrySeconds = 6 * 60 * 60;
    public const int RecheckWhileOffSeconds = 5 * 60;
    public const int RecheckWhileInProgressSeconds = 30;
    public const double RetryGrowthFactor = 2;
    public const int MaxRetryAfterSeconds = 60 * 60;

    /// <summary>
    /// The wait before the next pass after <paramref name="failures"/> failures in a row (at least one).
    /// </summary>
    /// <param name="failures">How many passes failed in a row</param>
    public static TimeSpan RetryDelay(int failures) =>
        TimeSpan.FromSeconds(Math.Min(FirstRetrySeconds * Math.Pow(RetryGrowthFactor, Math.Max(failures, 1) - 1), MaxRetrySeconds));


    /// <summary>
    /// The wait before the next pass after <paramref name="failures"/> failures in a row when the speech service asked for
    /// <paramref name="retryAfter"/> (its <c>Retry-After</c>): the longer of the two, the service's wait at most
    /// <see cref="MaxRetryAfterSeconds"/>, so a hint never shortens the backoff and an absurd hint cannot park the installation.
    /// </summary>
    /// <param name="failures">How many passes failed in a row</param>
    /// <param name="retryAfter">The wait the service asked for, null for none</param>
    public static TimeSpan RetryDelay(int failures, TimeSpan? retryAfter)
    {
        var backoff = RetryDelay(failures);
        if (retryAfter is not { } asked)
        {
            return backoff;
        }

        var capped = TimeSpan.FromSeconds(Math.Min(asked.TotalSeconds, MaxRetryAfterSeconds));
        return capped > backoff ? capped : backoff;
    }
}
