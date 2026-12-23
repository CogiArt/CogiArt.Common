// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Auth.Sessions;

/// <summary>
/// A request the page sends on its own (polling, refreshing), not because the owner does something. The user interface marks it with
/// <see cref="HeaderName"/> (any value). Such a request does not count as a use of the session at a source.
/// </summary>
public static class KcBackgroundRequest
{
    public const string HeaderName = "X-Kc-Background";

    public static bool IsMarked(HttpContext context) => context.Request.Headers.ContainsKey(HeaderName);
}
