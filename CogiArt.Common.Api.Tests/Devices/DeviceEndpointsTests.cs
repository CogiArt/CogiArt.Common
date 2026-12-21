// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Devices.Guards;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Devices;

/// <summary>
/// The Devices routes over HTTP: the owner asks for a code with a fresh session, the client pairs anonymously (never 401; a browser origin is refused by the hosting rule or the area rule), the owner sees
/// the progress, the device in the list (last use, address) and the audit; the device reads and ends itself. The refusals: wrong code,
/// bad name, malformed body, browser origin, no cookie, a stale session, the address brake. A session opened with a recovery code may
/// read everything but not create or cancel a code, rename or revoke. The guards find nothing to complain about.
/// </summary>
[TestFixture]
public class DeviceEndpointsTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private ManualTimeProvider _time = null!;
    private AuthTestHost _host = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(Start);
        _host = await DevicesTestHost.StartAsync(_time);
    }

    [TearDown]
    public async Task TearDown() => await _host.DisposeAsync();

    [Test]
    public async Task A_device_pairs_shows_up_and_ends_itself()
    {
        var cookie = await _host.SetUpOwnerAsync();
        var settings = await Json(await _host.GetAsync("/api/devices/settings", cookie));
        settings.GetProperty("scopes").GetArrayLength().ShouldBe(2);
        var created = await _host.PostAsync("/api/devices/pairing-code", new { label = "Office" }, cookie);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        created.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var code = (await Json(created)).GetProperty("code").GetString()!;
        (await Json(await _host.GetAsync("/api/devices/pairing-code", cookie))).GetProperty("state").GetString().ShouldBe("Waiting");

        var paired = await Pair(new { code, name = "Laptop", os = "win", arch = "arm64" }, address: "198.51.100.4");

        paired.StatusCode.ShouldBe(HttpStatusCode.Created);
        var answer = await Json(paired);
        var token = answer.GetProperty("token").GetString()!;
        answer.GetProperty("scope").GetString().ShouldBe(KcDevicesOptionsTests.ValidScope);
        answer.GetProperty("serverOrigin").GetString().ShouldNotBeNullOrEmpty();
        var status = await Json(await _host.GetAsync("/api/devices/pairing-code", cookie));
        status.GetProperty("state").GetString().ShouldBe("Paired");
        var listed = (await Json(await _host.GetAsync("/api/devices", cookie))).EnumerateArray().Single();
        listed.GetProperty("label").GetString().ShouldBe("Office");
        listed.GetProperty("state").GetString().ShouldBe("Active");
        listed.GetProperty("lastSeenIp").GetString().ShouldBe("198.51.100.4");
        listed.GetProperty("id").GetGuid().ShouldBe(status.GetProperty("deviceId").GetGuid());
        listed.ToString().ShouldNotContain(token);

        (await DevicesTestHost.CallAsync(_host, HttpMethod.Get, "/api/devices/self", token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await DevicesTestHost.CallAsync(_host, HttpMethod.Get, DevicesTestHost.FetchRoute, token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await DevicesTestHost.CallAsync(_host, HttpMethod.Delete, "/api/devices/self", token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await DevicesTestHost.CallAsync(_host, HttpMethod.Get, "/api/devices/self", token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var rows = (await Json(await _host.GetAsync("/api/devices/events?page=1&pageSize=10", cookie))).EnumerateArray().ToList();
        rows.Count(row => row.TryGetProperty("ipHash", out var hidden)).ShouldBe(0);
        string? AddressOf(string kind) => rows.Single(row => row.GetProperty("kind").GetString() == kind).GetProperty("address").GetString();
        AddressOf("SelfRevoked").ShouldBe("Same");
        AddressOf("Paired").ShouldBe("Other");
        var kinds = rows.Select(row => row.GetProperty("kind").GetString()).ToList();
        kinds.ShouldBe(["SelfRevoked", "Paired", "CodeCreated"], ignoreOrder: true);
    }

    [Test]
    public async Task The_pairing_call_refuses_without_ever_answering_401()
    {
        var cookie = await _host.SetUpOwnerAsync();
        var code = await CodeAsync(cookie);

        var wrong = await Pair(new { code = "0000-0000", name = "Laptop" }, bearer: "garbage");
        wrong.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Json(wrong)).GetProperty("title").GetString().ShouldBe("CodeInvalid");
        (await Pair(new { code, name = " " })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Pair("not json")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Pair(new { code, name = "Laptop" }, origin: "chrome-extension://abc")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var flood = await Pair(new { code = "0000-0000", name = "Laptop" }, address: "198.51.100.77");
        flood.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        flood.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(1));
        var unknown = await Pair(new { code, name = "Laptop" }, address: AuthTestHost.NoAddress);
        unknown.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Json(unknown)).GetProperty("title").GetString().ShouldBe("AddressUnknown");
        _time.Advance(TimeSpan.FromSeconds(1));
        (await Pair(new { code, name = "Laptop" })).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task A_password_change_ends_the_waiting_code_of_the_same_session()
    {
        var cookie = await _host.SetUpOwnerAsync();
        var code = await CodeAsync(cookie);

        (await _host.PostAsync("/api/session/password", new { currentPassword = AuthTestHost.Password, newPassword = "a new long password" }, cookie))
            .IsSuccessStatusCode.ShouldBeTrue();

        (await Pair(new { code, name = "Laptop" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task One_address_is_throttled_with_retry_after()
    {
        var cookie = await _host.SetUpOwnerAsync();
        await CodeAsync(cookie);
        for (var wrong = 0; wrong < 5; wrong++)
        {
            await Pair(new { code = "0000-0000", name = "Laptop" });
            _time.Advance(TimeSpan.FromSeconds(1));
        }

        var refused = await Pair(new { code = "0000-0000", name = "Laptop" });

        refused.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        refused.Headers.RetryAfter.ShouldNotBeNull();
    }

    [Test]
    public async Task Owner_routes_need_the_cookie_and_a_new_code_a_fresh_session()
    {
        var cookie = await _host.SetUpOwnerAsync();
        var token = (await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime)).Token;

        (await _host.GetAsync("/api/devices")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await DevicesTestHost.CallAsync(_host, HttpMethod.Get, "/api/devices", token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        _time.Advance(TimeSpan.FromMinutes(OwnerSessionDefaults.FreshMinutes + 1));
        var stale = await _host.PostAsync("/api/devices/pairing-code", new { }, cookie);
        stale.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        stale.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.HeaderValue]);
        (await _host.GetAsync("/api/devices", cookie)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_code_request_checks_label_scope_and_the_limit()
    {
        var cookie = await _host.SetUpOwnerAsync();

        (await _host.PostAsync("/api/devices/pairing-code", new { scope = "other" }, cookie)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _host.PostAsync("/api/devices/pairing-code", new { label = "bad\u202Elabel" }, cookie)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        for (var added = 0; added < 10; added++)
        {
            await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime);
        }

        var full = await _host.PostAsync("/api/devices/pairing-code", new { }, cookie);
        full.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await Json(full)).GetProperty("title").GetString().ShouldBe("TooManyDevices");
    }

    [Test]
    public async Task Rename_revoke_and_cancel()
    {
        var cookie = await _host.SetUpOwnerAsync();
        var (id, token) = await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime);

        (await _host.SendAsync(HttpMethod.Put, $"/api/devices/{id}", new { label = "Desk" }, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _host.SendAsync(HttpMethod.Put, $"/api/devices/{id}", new { label = "bad\u200Bname" }, cookie)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _host.SendAsync(HttpMethod.Put, $"/api/devices/{Guid.NewGuid()}", new { label = "Desk" }, cookie)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _host.SendAsync(HttpMethod.Delete, $"/api/devices/{id}", cookie: cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _host.SendAsync(HttpMethod.Delete, $"/api/devices/{Guid.NewGuid()}", cookie: cookie)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await DevicesTestHost.CallAsync(_host, HttpMethod.Get, DevicesTestHost.FetchRoute, token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await CodeAsync(cookie);
        (await _host.SendAsync(HttpMethod.Delete, "/api/devices/pairing-code", cookie: cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await Json(await _host.GetAsync("/api/devices/pairing-code", cookie))).GetProperty("state").GetString().ShouldBe("None");
    }

    [Test]
    public async Task A_restricted_session_reads_but_changes_nothing()
    {
        var cookie = await _host.SetUpOwnerAsync();
        var (id, _) = await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime);
        await using (var context = TestDatabase.CreateDevicesContext())
        {
            await context.Set<OwnerSession>().ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RecoveryRestricted, true));
        }

        foreach (var path in new[] { "/api/devices/settings", "/api/devices", "/api/devices/pairing-code", "/api/devices/events" })
        {
            (await _host.GetAsync(path, cookie)).StatusCode.ShouldBe(HttpStatusCode.OK, path);
        }

        foreach (var (method, path) in new[]
                 {
                     (HttpMethod.Post, "/api/devices/pairing-code"), (HttpMethod.Delete, "/api/devices/pairing-code"),
                     (HttpMethod.Put, $"/api/devices/{id}"), (HttpMethod.Delete, $"/api/devices/{id}"),
                 })
        {
            var refused = await _host.SendAsync(method, path, method == HttpMethod.Delete ? null : new { label = "x" }, cookie);
            refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
            refused.Headers.GetValues(KcRecoveryRestriction.HeaderName).ShouldBe([KcRecoveryRestriction.HeaderValue]);
        }
    }

    [Test]
    public void Every_owner_route_is_gated_and_the_guards_are_clean()
    {
        var endpoints = _host.App.Services.GetRequiredService<EndpointDataSource>().Endpoints;

        KcRecoveryRestriction.Ungated(endpoints, KcAuthOptions.DefaultSchemeName).ShouldNotContain(key => key.Contains("api/devices"));
        DevicesGuards.EndpointViolations(_host.App.Services, KcAuthOptions.DefaultSchemeName).ShouldBeEmpty();
    }

    private async Task<string> CodeAsync(string cookie) =>
        (await Json(await _host.PostAsync("/api/devices/pairing-code", new { }, cookie))).GetProperty("code").GetString()!;

    private Task<HttpResponseMessage> Pair(object body, string? origin = null, string? address = null, string? bearer = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/devices/pair")
        {
            Content = body is string raw ? new StringContent(raw, System.Text.Encoding.UTF8, "application/json") : JsonContent.Create(body),
        };
        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        if (address is not null)
        {
            request.Headers.Add(AuthTestHost.AddressHeader, address);
        }

        if (bearer is not null)
        {
            request.Headers.Add("Authorization", "Bearer " + bearer);
        }

        return _host.Client.SendAsync(request);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
}
