// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Setup;

/// <summary>
/// The answer of the setup code gate.
/// </summary>
/// <param name="Result">Accepted, refused or blocked</param>
/// <param name="RetryAfter">How long the block still lasts; null unless blocked</param>
public sealed record SetupCodeVerdict(SetupCodeCheck Result, TimeSpan? RetryAfter);