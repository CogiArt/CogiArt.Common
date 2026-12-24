// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Request feature of a connection of the proxy's Unix socket (no client address before the forwarded headers were applied). Only the
/// hosting step of the server mode sets it; no header can.
/// </summary>
internal sealed class KcProxySocketConnection
{
    internal static readonly KcProxySocketConnection Instance = new();

    private KcProxySocketConnection()
    {
    }
}
