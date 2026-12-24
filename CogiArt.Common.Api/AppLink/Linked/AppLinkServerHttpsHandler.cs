// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// In the server mode every call to the source is https, also to the own machine: any program there can listen on a port, so a
/// stored http address does not connect. A call of root's pairing and every call of a link root attested as one of this server go
/// through a client of their own that dials this machine only (<see cref="AppLinkThisMachineDialer"/>), so no token leaves it and no
/// connection opened elsewhere is used again.
/// </summary>
/// <param name="options">The hosting mode</param>
/// <param name="scopes">Reads the link row, in an app that has one</param>
/// <param name="handlers">The client that stays on this machine</param>
internal sealed class AppLinkServerHttpsHandler(
    IOptions<CogiArtCommonOptions> options, IServiceScopeFactory scopes, IHttpMessageHandlerFactory handlers) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (options.Value.Hosting.IsServer)
        {
            if (request.RequestUri is not { } target || target.Scheme != Uri.UriSchemeHttps)
            {
                throw new HttpRequestException("In the server mode the source is reached by https only.");
            }

            if ((request.Options.TryGetValue(AppLinkRequestOptions.ThisMachineOnly, out var pairing) && pairing)
                || await IsAttestedAsync(target, cancellationToken))
            {
                using var thisServer = new HttpMessageInvoker(
                    handlers.CreateHandler(AppLinkHttpClientNames.SourceOfThisServer), disposeHandler: false);
                return await thisServer.SendAsync(request, cancellationToken);
            }
        }

        return await base.SendAsync(request, cancellationToken);
    }

    private async Task<bool> IsAttestedAsync(Uri target, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return scope.ServiceProvider.GetService<IAppLinkLinkedStore>() is { } store
            && await store.ReadAsync(cancellationToken) is { } link && link.SameServerLinkId == link.LinkId
            && Uri.TryCreate(link.SourceAddress, UriKind.Absolute, out var source) && source.Authority == target.Authority;
    }
}
