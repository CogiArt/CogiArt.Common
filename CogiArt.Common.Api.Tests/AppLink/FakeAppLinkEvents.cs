// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>The source app's alarm as a test sets it.</summary>
internal sealed class FakeAppLinkEvents : IAppLinkEvents
{
    internal List<Guid> Connected { get; } = [];

    internal Exception? Failure { get; set; }

    public Task ConnectedAsync(Guid linkId, string appName, HttpContext context, CancellationToken cancellationToken)
    {
        Connected.Add(linkId);
        return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
    }
}
