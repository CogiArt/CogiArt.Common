// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>The newest rows of the sign-in log and, apart, the newest events that matter, each the newest first.</summary>
/// <param name="Items">The rows</param>
/// <param name="TotalCount">All rows of the log</param>
/// <param name="Important">The events that matter, also those older than the rows</param>
public sealed record SignInEventItemPage(
    IReadOnlyList<SignInEventItem> Items, int TotalCount, IReadOnlyList<SignInEventItem> Important);
