// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>A page of the sign-in log, the newest first.</summary>
/// <param name="Items">The rows</param>
/// <param name="TotalCount">All rows of the log</param>
/// <param name="Page">The page, from 1</param>
/// <param name="PageSize">Rows per page</param>
public sealed record SignInEventItemPage(IReadOnlyList<SignInEventItem> Items, int TotalCount, int Page, int PageSize);