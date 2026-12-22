// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.AppLink;

/// <summary>The default: a connected app is not reported anywhere.</summary>
public sealed class NoAppLinkEvents : IAppLinkEvents
{
    public Task ConnectedAsync(Guid linkId, string appName, HttpContext context, CancellationToken cancellationToken) => Task.CompletedTask;
}
