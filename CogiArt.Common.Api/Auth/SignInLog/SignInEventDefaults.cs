// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.SignInLog;

/// <summary>
/// The sign-in log keeps a row <see cref="RetentionDays"/> days; the sweep of the log, the brake and the ended sessions runs every
/// <see cref="SweepIntervalHours"/> hours; a list page holds at most <see cref="MaxPageSize"/> rows.
/// </summary>
public static class SignInEventDefaults
{
    public const int RetentionDays = 180;
    public const int SweepIntervalHours = 6;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
    public const int MaxPage = 10000;
}