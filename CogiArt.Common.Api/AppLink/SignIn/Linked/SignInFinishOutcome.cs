// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>What a finish brought.</summary>
/// <param name="Refusal">One of <see cref="SignInFinishReasons"/>; null when it succeeded</param>
/// <param name="Kind">The kind of the attempt, which this app stored; only told with a success</param>
public sealed record SignInFinishOutcome(string? Refusal, SignInKind Kind = SignInKind.Open);
