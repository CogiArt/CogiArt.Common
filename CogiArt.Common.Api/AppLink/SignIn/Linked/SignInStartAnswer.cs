// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>The answer of <see cref="SignInRoutes.Start"/>: what the page hands to the source.</summary>
/// <param name="AttemptId">Names the attempt at <see cref="SignInRoutes.Finish"/></param>
/// <param name="Request">The request for the source; it holds no secret</param>
public sealed record SignInStartAnswer(Guid AttemptId, string Request);
