// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The host of an address as it is shown for a confirmation: in its ASCII form, so that a letter of another script that looks like a
/// Latin one is seen, with the port when it is not the default one.
/// </summary>
public static class KcDisplayHost
{
    public static string Of(string? address) => Uri.TryCreate(address, UriKind.Absolute, out var uri) ? Of(uri) : string.Empty;

    public static string Of(Uri address)
    {
        var host = address.HostNameType == UriHostNameType.IPv6 ? address.Host : address.IdnHost;
        return address.IsDefaultPort ? host : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{host}:{address.Port}");
    }
}
