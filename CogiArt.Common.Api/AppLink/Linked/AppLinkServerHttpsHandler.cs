// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// In the server mode every call to the source is https, also to the own machine: any program there can listen on a port, so a
/// stored http address does not connect. A link root attested as one of this server is called only when its host name leads to this
/// machine, so its token never leaves it.
/// </summary>
/// <param name="options">The hosting mode</param>
/// <param name="scopes">Reads the link row, in an app that has one</param>
/// <param name="resolver">Looks a host name up</param>
internal sealed class AppLinkServerHttpsHandler(
    IOptions<CogiArtCommonOptions> options, IServiceScopeFactory scopes, AppLinkNameResolver resolver) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (options.Value.Hosting.IsServer)
        {
            if (request.RequestUri is not { } target || target.Scheme != Uri.UriSchemeHttps)
            {
                throw new HttpRequestException("In the server mode the source is reached by https only.");
            }

            if (await IsAttestedAsync(target, cancellationToken) && !await IsThisMachineAsync(target, cancellationToken))
            {
                throw new HttpRequestException("The source of this server is reached on this machine only; its name leads elsewhere.");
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

    private async Task<bool> IsThisMachineAsync(Uri target, CancellationToken cancellationToken)
    {
        try
        {
            var addresses = await resolver.ResolveAsync(target.DnsSafeHost, cancellationToken);
            return addresses.Length > 0 && addresses.All(IPAddress.IsLoopback);
        }
        catch (SocketException)
        {
            return false;
        }
    }
}
