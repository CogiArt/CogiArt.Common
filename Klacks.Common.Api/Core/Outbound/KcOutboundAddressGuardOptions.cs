// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Core.Outbound;

/// <summary>
/// The opt-in guard against outbound requests to private and internal addresses (SSRF) of the clients whose address the owner enters
/// at runtime: the LLM clients (<c>llm</c>, <c>llm-sync</c>, <c>llm-discovery</c>) and the cloud speech client (<c>cloud-stt</c>). The
/// local speech and cleanup clients (<c>local-stt</c>, <c>local-cleanup</c>) are not guarded: their addresses come only from the app's
/// configuration, never from the owner or the database. Off by default in both hosting modes, because local AI and local networks are
/// essential: the library never blocks private addresses on its own. With <see cref="Enabled"/> true every resolved address is checked
/// when a connection is opened (DNS rebinding included) and loopback, link-local (cloud metadata), private, CGNAT, unspecified,
/// multicast and reserved addresses are refused unless an entry of <see cref="AllowedPrivateEndpoints"/> allows them.
/// </summary>
/// <param name="Enabled">True switches the guard on, false keeps it off; null (default) is off too, and the server mode then writes a
/// start warning that the app has not decided</param>
/// <param name="AllowedPrivateEndpoints">Host names, addresses and CIDR networks the guard lets through, e.g. <c>localhost:11434</c>,
/// <c>192.168.1.20:11434</c> or <c>10.0.5.0/24</c> (see <see cref="KcAllowedEndpoint"/>); checked at the start</param>
public sealed class KcOutboundAddressGuardOptions
{
    public const string InvalidEndpointMessage =
        "OutboundAddressGuard.AllowedPrivateEndpoints must contain host names, addresses (each with an optional port 1-65535, an IPv6 address with a port in brackets) or CIDR networks without a port.";

    public const string ForeignPrimaryHandlerMessage =
        "The outbound address guard is on, but the app's ILlmHttpClientCustomizer gives a primary handler the guard cannot check (not a SocketsHttpHandler, one with its own ConnectCallback, or one that uses a proxy). Return null, or a SocketsHttpHandler with UseProxy = false and without a ConnectCallback.";

    public const string ServerModeUndecidedWarning =
        "The server mode runs without the outbound address guard: a model or speech address the owner enters may point at internal services (cloud metadata, the database). Set OutboundAddressGuard.Enabled to true (with AllowedPrivateEndpoints for local AI) or to false to confirm.";

    public bool? Enabled { get; set; }

    public IList<string> AllowedPrivateEndpoints { get; set; } = [];

    public bool IsOn => Enabled == true;

    /// <summary>True when every entry of <see cref="AllowedPrivateEndpoints"/> parses.</summary>
    public bool AreEndpointsValid() => (AllowedPrivateEndpoints ?? []).All(entry => KcAllowedEndpoint.TryParse(entry, out _));

    /// <summary>The parsed entries; malformed ones (refused at the start) are left out.</summary>
    public IReadOnlyList<KcAllowedEndpoint> ParsedEndpoints() =>
        (AllowedPrivateEndpoints ?? [])
            .Select(entry => KcAllowedEndpoint.TryParse(entry, out var endpoint) ? endpoint : null)
            .OfType<KcAllowedEndpoint>()
            .ToList();
}
