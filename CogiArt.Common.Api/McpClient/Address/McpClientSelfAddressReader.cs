// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.McpClient.Address;

/// <summary>
/// Reads the app's own addresses at the moment of the check from the server's listening addresses (a test server has none) and the
/// public origin of the server mode.
/// </summary>
/// <param name="services">The app's services (the server is optional)</param>
/// <param name="options">The library options (hosting)</param>
public sealed class McpClientSelfAddressReader(IServiceProvider services, IOptions<CogiArtCommonOptions> options)
{
    private const string WildcardPlus = "+";
    private const string WildcardStar = "*";
    private const string WildcardHost = "wildcard.invalid";

    public McpClientSelfAddresses Read()
    {
        var listening = services.GetService<IServer>()?.Features.Get<IServerAddressesFeature>()?.Addresses ?? [];
        var uris = listening
            .Select(address => address.Replace("//" + WildcardPlus, "//" + WildcardHost).Replace("//" + WildcardStar, "//" + WildcardHost))
            .Select(address => Uri.TryCreate(address, UriKind.Absolute, out var uri) ? uri : null)
            .OfType<Uri>()
            .ToList();
        var origins = uris.Select(uri => uri.GetLeftPart(UriPartial.Authority)).ToList();
        if (options.Value.Hosting.NormalizedPublicOrigin is { } publicOrigin)
        {
            origins.Add(publicOrigin);
        }

        return new McpClientSelfAddresses(uris.Select(uri => uri.Port).Distinct().ToList(), origins);
    }

    public override string ToString() => nameof(McpClientSelfAddressReader);
}
