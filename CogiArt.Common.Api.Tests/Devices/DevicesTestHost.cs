// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Tokens;
using CogiArt.Common.Api.Devices;
using CogiArt.Common.Api.Devices.Auth;
using CogiArt.Common.Api.Devices.Endpoints;
using CogiArt.Common.Api.Devices.Store;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Common.Api.Tests.Devices;

/// <summary>
/// The Devices test host: the Auth test host over <see cref="DevicesTestDbContext"/> with the Devices area on (scopes <c>fetch</c> and
/// <c>read</c>) and its routes mapped, plus two app routes: <see cref="FetchRoute"/> for scope <c>fetch</c> answering the caller, and <see cref="OwnerRoute"/>
/// for the owner cookie. Devices can be stored directly with a known token.
/// </summary>
internal static class DevicesTestHost
{
    internal const string FetchRoute = "/api/test/device/fetch";
    internal const string OwnerRoute = "/api/test/owner";
    internal const string ReadScope = "read";

    internal static Task<AuthTestHost> StartAsync(TimeProvider time, Action<KcDevicesOptions>? configure = null, Action<WebApplication>? map = null) =>
        AuthTestHost.StartAsync<DevicesTestDbContext>(
            time: time,
            common: options =>
            {
                options.Devices.Enabled = true;
                KcDevicesOptionsTests.Valid(options.Devices);
                options.Devices.Scopes = [KcDevicesOptionsTests.ValidScope, ReadScope];
                configure?.Invoke(options.Devices);
            },
            map: app =>
            {
                app.MapCogiArtCommonDevices();
                app.MapGet(FetchRoute, (HttpContext http) => Results.Ok(KcDeviceCallerReader.Read(http.User)))
                    .RequireDevice(KcDevicesOptionsTests.ValidScope);
                app.MapGet(OwnerRoute, () => Results.Ok()).RequireScheme(CogiArt.Common.Api.Auth.KcAuthOptions.DefaultSchemeName);
                map?.Invoke(app);
            });

    /// <summary>Stores an active device of owner 1 and returns its id and plain token.</summary>
    internal static async Task<(Guid Id, string Token)> AddDeviceAsync(
        DateTime createdUtc, string scope = KcDevicesOptionsTests.ValidScope, string? origin = null)
    {
        var generated = KcTokenGenerator.Generate(KcDevicesOptionsTests.ValidPrefix);
        var device = new PairedDevice
        {
            Id = Guid.NewGuid(), OwnerId = 1, Name = "Laptop", TokenHash = generated.Hash, DisplaySuffix = generated.DisplaySuffix,
            Scope = scope, Origin = origin, CreatedUtc = createdUtc,
        };
        await using var context = TestDatabase.CreateDevicesContext();
        context.Add(device);
        await context.SaveChangesAsync();
        return (device.Id, generated.PlainKey);
    }

    internal static Task<HttpResponseMessage> CallAsync(
        AuthTestHost host, HttpMethod method, string path, string? token, string? origin = null, string? address = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(KcDevicesAuthentication.BearerScheme, token);
        }

        if (origin is not null)
        {
            request.Headers.Add(HeaderNames.Origin, origin);
        }

        if (address is not null)
        {
            request.Headers.Add(AuthTestHost.AddressHeader, address);
        }

        return host.Client.SendAsync(request);
    }
}
