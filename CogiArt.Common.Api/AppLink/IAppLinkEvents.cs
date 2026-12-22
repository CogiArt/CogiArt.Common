// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.AppLink;

/// <summary>Tells the source app that another app connected, so it can alert the owner. Default: nothing.</summary>
public interface IAppLinkEvents
{
    /// <param name="linkId">The new link</param>
    /// <param name="appName">The name the app gave, cleaned; not proven</param>
    /// <param name="context">The exchange request</param>
    Task ConnectedAsync(Guid linkId, string appName, HttpContext context, CancellationToken cancellationToken);
}
