// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace CogiArt.Common.Api.Core.Endpoints;

/// <summary>
/// Tells whether a host names this machine (localhost or a loopback address). It only chooses defaults, such as whether answers are
/// read aloud by a speech service on the owner's own computer; it never allows or blocks an address.
/// </summary>
public static class LocalMachineHostRule
{
    private const string LocalHostName = "localhost";

    /// <param name="host">The host of an address, without brackets</param>
    public static bool IsThisMachine(string host) =>
        string.Equals(host, LocalHostName, StringComparison.OrdinalIgnoreCase)
        || (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));
}
