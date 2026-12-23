// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Auth.Sessions;

/// <summary>
/// A further condition on the owner's sessions, asked after a session cookie passed the session rows, and told about a sign-out.
/// </summary>
public interface IOwnerSessionGate
{
    /// <summary>Whether this session still holds; a gate that says no has ended it itself.</summary>
    Task<bool> HoldsAsync(HttpContext context, ValidatedOwnerSession session, CancellationToken cancellationToken);

    /// <summary>The browser of this request signs out; also called without a valid session.</summary>
    Task SigningOutAsync(HttpContext context, ValidatedOwnerSession? session, CancellationToken cancellationToken);
}
