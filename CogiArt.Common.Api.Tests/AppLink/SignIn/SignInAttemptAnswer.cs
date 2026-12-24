// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>What one browser holds after start: the attempt, the request for the source and its attempt cookie.</summary>
internal sealed record SignInAttemptAnswer(Guid AttemptId, string Request, string Cookie, string? HousePage);
