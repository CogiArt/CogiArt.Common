// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.SignInLog;

/// <summary>
/// The sign-in log keeps a row <see cref="RetentionDays"/> days; the sweep of the log, the brake and the ended sessions runs every
/// <see cref="SweepIntervalHours"/> hours; the log is answered in one piece with at most the newest <see cref="MaxShown"/> rows and,
/// apart, the newest <see cref="MaxImportantShown"/> events that matter. A reset of the sign-in is told until
/// <see cref="ResetToldWithin"/> succeeded rows followed it.
/// </summary>
public static class SignInEventDefaults
{
    public const int RetentionDays = 180;
    public const int SweepIntervalHours = 6;
    public const int MaxShown = 200;
    public const int MaxImportantShown = 50;
    public const int ResetToldWithin = 20;
}