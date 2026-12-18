// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Microsoft.Extensions.Logging;

namespace Klacks.Common.Api.Core.Outbound;

/// <summary>
/// Puts the outbound address rule (<see cref="KcOutboundAddressRule"/>) on the primary handler of a guarded client. With the guard off
/// (the default) the handler is returned untouched, its <c>ConnectCallback</c> stays null and every connection is opened as before.
/// With the guard on a <see cref="SocketsHttpHandler"/> without a connect step gets the rule; any other handler (an app's own handler
/// the guard cannot check) fails closed with <see cref="KcOutboundAddressGuardOptions.ForeignPrimaryHandlerMessage"/>, so the guard is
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
    public const string LogCategory = "Klacks.Common.Outbound";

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

        if (handler is not SocketsHttpHandler { ConnectCallback: null } sockets)
        {
            throw new InvalidOperationException(KcOutboundAddressGuardOptions.ForeignPrimaryHandlerMessage);
        }

        sockets.ConnectCallback = new KcOutboundAddressRule(_allowed, clientName, _logger, resolve).ConnectAsync;
        return sockets;
    }

    public override string ToString() => nameof(KcOutboundAddressGuard);
}
