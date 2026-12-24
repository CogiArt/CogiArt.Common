// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>The answer of <see cref="SignInRoutes.Refuse"/>.</summary>
/// <param name="ReturnAddress">Where a plain browser goes back to; null when no announced request was refused</param>
public sealed record SignInRefuseAnswer(string? ReturnAddress);
