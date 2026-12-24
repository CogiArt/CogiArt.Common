// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>The answer of <see cref="SignInRoutes.Start"/>: what the page hands to the source.</summary>
/// <param name="AttemptId">Names the attempt at <see cref="SignInRoutes.Finish"/>, in the same form as the request does</param>
/// <param name="Request">The request for the source; it holds no secret</param>
/// <param name="HousePage">Where a plain browser takes the request; left out when the source is not reached at a plain origin</param>
public sealed record SignInStartAnswer(
    [property: JsonConverter(typeof(SignInAttemptIdConverter))] Guid AttemptId, string Request,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? HousePage = null);
