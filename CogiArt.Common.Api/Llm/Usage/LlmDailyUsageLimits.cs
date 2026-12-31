// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Usage;

/// <summary>
/// Limits of the daily count. A row is kept <see cref="RetentionDays"/> days, as long as the sign-in log keeps a row
/// (<see cref="Auth.SignInLog.SignInEventDefaults.RetentionDays"/>); writing one call waits at most <see cref="WriteLimit"/>.
/// </summary>
public static class LlmDailyUsageLimits
{
    public const int RetentionDays = 180;
    public static readonly TimeSpan WriteLimit = TimeSpan.FromSeconds(2);
}
