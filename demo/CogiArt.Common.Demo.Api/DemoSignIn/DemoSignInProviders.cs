// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Demo.Api.DemoSignIn;

/// <summary>A source that shares no provider and alerts nobody: the demo only shows the sign-in.</summary>
public sealed class DemoSignInProviders : ISharedAiProviderReader, IAppLinkEvents
{
    public Task<bool> IsLockedAsync(CancellationToken cancellationToken) => Task.FromResult(false);

    public Task<SharedAiProviderSet> ReadAsync(CancellationToken cancellationToken) => Task.FromResult(new SharedAiProviderSet());

    public Task ConnectedAsync(Guid linkId, string appName, HttpContext context, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
