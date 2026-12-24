// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// In the server mode every call to the source is https, also to the own machine: any program there can listen on a port, so a
/// stored http address does not connect.
/// </summary>
/// <param name="options">The hosting mode</param>
internal sealed class AppLinkServerHttpsHandler(IOptions<CogiArtCommonOptions> options) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        options.Value.Hosting.IsServer && request.RequestUri?.Scheme != Uri.UriSchemeHttps
            ? throw new HttpRequestException("In the server mode the source is reached by https only.")
            : base.SendAsync(request, cancellationToken);
}
