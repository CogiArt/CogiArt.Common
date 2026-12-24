// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// In the server mode every call to the source is https, also to the own machine: any program there can listen on a port, so a
/// stored http address does not connect. In every mode a call of a pairing, of the sign-in and of a link attested as one of this
/// machine goes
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
        var target = request.RequestUri;
        if (options.Value.Hosting.IsServer && target?.Scheme != Uri.UriSchemeHttps)
        {
            throw new HttpRequestException("In the server mode the source is reached by https only.");
        }

        if ((request.Options.TryGetValue(AppLinkRequestOptions.ThisMachineOnly, out var marked) && marked)
            || (options.Value.Hosting.IsServer && target is not null && await IsAttestedAsync(target, cancellationToken)))
        {
            using var thisMachine = new HttpMessageInvoker(
                handlers.CreateHandler(AppLinkHttpClientNames.SourceOfThisServer), disposeHandler: false);
            return await thisMachine.SendAsync(request, cancellationToken);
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
