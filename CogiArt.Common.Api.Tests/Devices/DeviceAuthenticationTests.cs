// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Common.Api.Devices;
using CogiArt.Common.Api.Devices.Store;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Devices;

/// <summary>
/// The device token sign-in on an app route marked with <c>RequireDevice</c>: an active device with the route's scope passes and the
/// caller is readable; a missing, unknown, revoked or expired token is one 401 with the bearer challenge; another scope is 403; a device
/// token never opens a cookie route and the cookie never a device route; a browser origin is refused unless listed and equal to the
/// device's bound origin; the brake answers 429; the last use and its address are written at most once per interval.
/// </summary>
[TestFixture]
public class DeviceAuthenticationTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private ManualTimeProvider _time = null!;
    private AuthTestHost? _host;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(Start);
    }

    [TearDown]
    public async Task TearDown()
    {
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }
    }

    [Test]
    public async Task An_active_device_with_the_scope_passes_and_its_use_is_written()
    {
        var host = await StartAsync();
        var (id, token) = await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime);

        var response = await Call(host, token, address: "198.51.100.4");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var caller = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        caller.GetProperty("deviceId").GetGuid().ShouldBe(id);
        caller.GetProperty("ownerId").GetInt32().ShouldBe(1);
        caller.GetProperty("scope").GetString().ShouldBe(KcDevicesOptionsTests.ValidScope);
        var row = await Row();
        (row.LastUsedUtc, row.LastSeenIp).ShouldBe((Start.UtcDateTime, "198.51.100.4"));
    }

    [Test]
    public async Task The_last_use_is_written_at_most_once_per_interval()
    {
        var host = await StartAsync();
        var (_, token) = await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime);
        await Call(host, token, address: "198.51.100.4");
        _time.Advance(TimeSpan.FromSeconds(299));

        (await Call(host, token, address: "198.51.100.5")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Row()).LastSeenIp.ShouldBe("198.51.100.4");

        _time.Advance(TimeSpan.FromSeconds(2));
        await Call(host, token, address: "198.51.100.5");
        (await Row()).LastSeenIp.ShouldBe("198.51.100.5");
    }

    [Test]
    public async Task Missing_unknown_revoked_and_expired_tokens_get_one_401_with_the_challenge()
    {
        var host = await StartAsync();
        var (id, token) = await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime);
        var (_, idle) = await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime.AddDays(-91));
        await using (var context = TestDatabase.CreateDevicesContext())
        {
            await context.Set<PairedDevice>().Where(device => device.Id == id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(device => device.RevokedUtc, Start.UtcDateTime));
        }

        foreach (var candidate in new[] { null, KcDevicesOptionsTests.ValidPrefix + new string('A', 43), "garbage", token, idle })
        {
            var response = await Call(host, candidate);
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            response.Headers.WwwAuthenticate.ToString().ShouldBe("Bearer");
            response.Headers.CacheControl!.NoStore.ShouldBeTrue();
            (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        }
    }

    [Test]
    public async Task A_device_of_another_scope_is_forbidden()
    {
        var host = await StartAsync();
        var (_, token) = await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime, scope: DevicesTestHost.ReadScope);

        (await Call(host, token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task A_device_token_never_opens_a_cookie_route_and_the_cookie_never_a_device_route()
    {
        var host = await StartAsync();
        var (_, token) = await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime);
        var cookie = await host.SetUpOwnerAsync();

        (await DevicesTestHost.CallAsync(host, HttpMethod.Get, DevicesTestHost.OwnerRoute, token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await host.GetAsync(DevicesTestHost.FetchRoute, cookie)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Any_origin_is_refused_by_default()
    {
        var host = await StartAsync();
        var (_, token) = await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime);

        (await Call(host, token, origin: "chrome-extension://abc")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task With_an_allow_list_only_the_bound_origin_passes()
    {
        var host = await StartAsync(options =>
        {
            options.OriginMode = DeviceOriginMode.AllowList;
            options.AllowedOrigins = ["chrome-extension://*"];
        });
        var (_, bound) = await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime, origin: "chrome-extension://abc");
        var (_, native) = await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime);

        (await Call(host, bound, origin: "chrome-extension://abc")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Call(host, bound, origin: "chrome-extension://other")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Call(host, bound)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Call(host, native)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Call(host, native, origin: "chrome-extension://abc")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Call(host, bound, origin: "https://evil.example")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task The_brake_answers_429_after_the_failures_of_one_address()
    {
        var host = await StartAsync(options => options.Brake.FailedSignInsPerAddress = 2);
        var (_, token) = await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime);
        var wrong = KcDevicesOptionsTests.ValidPrefix + new string('B', 43);
        await Call(host, wrong);
        await Call(host, wrong);

        (await Call(host, token)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await Call(host, token, address: "198.51.100.9")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private async Task<AuthTestHost> StartAsync(Action<KcDevicesOptions>? configure = null) =>
        _host = await DevicesTestHost.StartAsync(_time, configure);

    private static Task<HttpResponseMessage> Call(AuthTestHost host, string? token, string? origin = null, string? address = null) =>
        DevicesTestHost.CallAsync(host, HttpMethod.Get, DevicesTestHost.FetchRoute, token, origin, address);

    private static async Task<PairedDevice> Row()
    {
        await using var context = TestDatabase.CreateDevicesContext();
        return await context.Set<PairedDevice>().AsNoTracking().FirstAsync();
    }
}
