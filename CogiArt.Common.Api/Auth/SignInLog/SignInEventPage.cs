// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.SignInLog;

/// <summary>
/// One page of the sign-in log, the newest first.
/// </summary>
/// <param name="Items">The rows of the page</param>
/// <param name="TotalCount">All rows of the log</param>
/// <param name="Page">The page number, from 1</param>
/// <param name="PageSize">Rows per page</param>
public sealed record SignInEventPage(IReadOnlyList<SignInEvent> Items, int TotalCount, int Page, int PageSize);