// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Core.Outbound;

/// <summary>
/// Puts the outbound address rule (<see cref="KcOutboundAddressRule"/>) on the primary handler of a guarded client. With the guard off
/// (the default) the handler is returned untouched, its <c>ConnectCallback</c> stays null and every connection is opened as before.
/// With the guard on a <see cref="SocketsHttpHandler"/> without a connect step and without a proxy gets the rule (through a proxy the
/// connect step would only see the proxy's address); any other handler (an app's own handler the guard cannot check) fails closed with <see cref="KcOutboundAddressGuardOptions.ForeignPrimaryHandlerMessage"/>, so the guard is
/// never silently skipped.
/// </summary>
/// <param name="options">The guard options; null keeps the guard off</param>
/// <param name="loggers">Creates the logger of refusals; null logs nothing</param>
/// <param name="resolve">Resolves a host name (the system resolver by default; tests pass their own)</param>
public sealed class KcOutboundAddressGuard(
    KcOutboundAddressGuardOptions? options,
    ILoggerFactory? loggers = null,
    Func<string, CancellationToken, Task<IPAddress[]>>? resolve = null)
{
    public const string LogCategory = "CogiArt.Common.Outbound";

    private readonly IReadOnlyList<KcAllowedEndpoint> _allowed = options?.ParsedEndpoints() ?? [];
    private readonly ILogger? _logger = loggers?.CreateLogger(LogCategory);

    public bool IsOn { get; } = options?.IsOn == true;

    /// <param name="clientName">The named client the handler belongs to</param>
    /// <param name="handler">The primary handler the client would use</param>
    /// <returns>The same handler, with the guard's connect step when the guard is on</returns>
    public HttpMessageHandler Apply(string clientName, HttpMessageHandler handler)
    {
        if (!IsOn)
        {
            return handler;
        }

        if (!CanGuard(handler))
        {
            throw new InvalidOperationException(KcOutboundAddressGuardOptions.ForeignPrimaryHandlerMessage);
        }

        var sockets = (SocketsHttpHandler)handler;
        sockets.ConnectCallback = new KcOutboundAddressRule(_allowed, clientName, _logger, resolve).ConnectAsync;
        return sockets;
    }

    /// <param name="handler">A primary handler</param>
    /// <returns>True for a <see cref="SocketsHttpHandler"/> without a connect step of its own and without a proxy</returns>
    public static bool CanGuard(HttpMessageHandler handler) => handler is SocketsHttpHandler { ConnectCallback: null, UseProxy: false };

    /// <param name="handler">The primary handler a client was built with</param>
    /// <returns>True when it carries the guard's own connect step and uses no proxy</returns>
    public static bool IsGuarded(HttpMessageHandler? handler) =>
        handler is SocketsHttpHandler { UseProxy: false, ConnectCallback.Target: KcOutboundAddressRule };

    public override string ToString() => nameof(KcOutboundAddressGuard);
}
