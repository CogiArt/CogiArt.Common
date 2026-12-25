// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Auth;

/// <summary>
/// Says how far a session of the app's own is restricted. An app that keeps its own sessions (AppLink.SignInOnlyEnabled) registers its
/// implementation before AddCogiArtCommon; the recovery gate (<see cref="KcRecoveryRestriction"/>) asks it on the library's owner routes,
/// and the routes that ask for a proof only for some requests refuse a restricted session there.
/// </summary>
public interface IAppSessionRestriction
{
    /// <param name="http">The current request, after its authentication</param>
    /// <returns>The restriction of the valid session the request carries; <see cref="KcSessionRestriction.None"/> without one,
    /// <see cref="KcSessionRestriction.Unknown"/> when the app cannot tell</returns>
    ValueTask<KcSessionRestriction> OfAsync(HttpContext http);
}
