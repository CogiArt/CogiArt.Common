// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>Signs a browser in with an emergency link, without asking the house.</summary>
public interface IEmergencyLinkSignIn
{
    /// <param name="http">The request, which gets the session cookie</param>
    /// <param name="text">The presented value</param>
    /// <param name="cancellationToken">Cancels the work before the link is used</param>
    /// <returns>True when this browser is signed in now; one that was already uses no link up</returns>
    Task<bool> SignInAsync(HttpContext http, string? text, CancellationToken cancellationToken);
}
