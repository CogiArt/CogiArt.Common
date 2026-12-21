// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.SecondFactor;

/// <summary>The outcome of a step of the second factor, with the wait of a lock.</summary>
/// <param name="Result">What happened</param>
/// <param name="RetryAfter">How long a lock still lasts</param>
public sealed record SecondFactorOutcome(SecondFactorResult Result, TimeSpan? RetryAfter = null);