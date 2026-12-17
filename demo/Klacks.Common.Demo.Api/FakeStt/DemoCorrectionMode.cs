// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Demo.Api.FakeStt;

/// <summary>
/// The values of <c>Demo:Speech:CorrectionMode</c>: <see cref="Fix"/> (default) corrects at once, <see cref="Slow"/> answers only after
/// <see cref="SlowAnswerSeconds"/> seconds, far beyond the shared deadline of the post-processing, so the text comes back marked
/// <c>uncorrected-timeout</c>, and <see cref="Off"/> offers no model, so the correction is <c>skipped</c>.
/// </summary>
public static class DemoCorrectionMode
{
    public const string Fix = "fix";
    public const string Slow = "slow";
    public const string Off = "off";
    public const int SlowAnswerSeconds = 10;
}
