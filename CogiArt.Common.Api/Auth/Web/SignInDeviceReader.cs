// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Auth.Sessions;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Common.Api.Auth.Web;

/// <summary>
/// Reads the device and the address of a request: the device from the User-Agent in the closed vocabulary (the header itself goes
/// nowhere), the address from the connection (in the server mode already set from the trusted proxy's forwarded headers). An IPv4 address
/// in IPv6 form is written as IPv4, a scope id is dropped; an unknown address stays null.
/// </summary>
public static class SignInDeviceReader
{
    /// <param name="context">The request</param>
    public static SignInDevice Read(HttpContext context)
    {
        var (platform, browser) = UserAgentClassifier.Classify(context.Request.Headers[HeaderNames.UserAgent].ToString());
        return new SignInDevice(platform, browser, AddressText(context.Connection.RemoteIpAddress));
    }

    private static string? AddressText(IPAddress? address) =>
        address is null ? null : (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : new IPAddress(address.GetAddressBytes())).ToString();
}