// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Address;

/// <summary>
/// The verdict of the address rule on a base URL: usable, not a URL of the accepted shape, plain http to a host that is not this
/// computer, https to a host the app did not list, the app's own address, or plain http in server mode.
/// </summary>
public enum McpClientAddressCheck
{
    Ok = 0,
    Invalid = 1,
    NotLoopback = 2,
    HostNotAllowed = 3,
    IsSelf = 4,
    HttpRefused = 5,
}
