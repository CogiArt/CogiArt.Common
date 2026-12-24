// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Sessions;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Auth.Web;

/// <summary>
/// The server-side session the cookie of the current request was validated against, set by <see cref="OwnerCookieEvents"/> and read
/// with <see cref="Of"/> by the session routes and the freshness check, so none of them reads the session row a second time.
/// </summary>
/// <param name="Session">The validated session</param>
public sealed record OwnerSessionFeature(ValidatedOwnerSession Session)
{
    /// <summary>True when the owner signs in at the house: nothing sensitive is done from this session.</summary>
    public bool AtHouse { get; init; }

    /// <param name="context">The current request</param>
    /// <returns>The validated session of the request, or null without a valid session cookie</returns>
    public static ValidatedOwnerSession? Of(HttpContext context) => context.Features.Get<OwnerSessionFeature>()?.Session;
}