// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using CogiArt.Common.Api.Core;
using System.Net;
using System.Text.Json;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.McpClient.Endpoints;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// The owner's McpClient routes over HTTP against a peer server: adding a connection lists its tools at once (New, Off) and answers the
/// summary with only the last four characters of the token; accepting a tool needs the fingerprint the owner saw (409 otherwise) and
/// Allowed only for a read-only tool; the field refusals and the limit; a new address needs a token; the audit pages with outcome names
/// and refuses a bad page; no cookie is 401, a stale session cannot add, a recovery session reads but changes nothing; mapping without
/// the area stops; every route is gated.
/// </summary>
[TestFixture]
public class McpClientEndpointsTests
{
    private const string Token = "peer_token_routes_WXYZ";
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 11, 0, 0, TimeSpan.Zero);
    private ManualTimeProvider _time = null!;
    private AuthTestHost _host = null!;
    private McpPeerHost _peer = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _peer = await McpPeerHost.StartAsync(Token);
        _time = new ManualTimeProvider(Start);
        _host = await AuthTestHost.StartAsync<McpClientTestDbContext>(
            time: _time,
            common: options =>
            {
                options.McpClient.Enabled = true;
                KcMcpClientOptionsTests.Valid(options.McpClient);
                options.McpClient.MaxConnections = 2;
            },
            map: app => app.MapCogiArtCommonMcpClient());
    }

    [TearDown]
    public async Task TearDown()
    {
        await _host.DisposeAsync();
        await _peer.DisposeAsync();
    }

    [Test]
    public async Task Add_list_accept_and_audit()
    {
        var cookie = await _host.SetUpOwnerAsync();
        var settings = await Json(await _host.GetAsync("/api/mcp-client/settings", cookie));
        settings.GetProperty("maxToolCallsPerRun").GetInt32().ShouldBe(10);

        var added = await _host.PostAsync("/api/mcp-client/connections", new { key = "peer", name = "Peer app", baseUrl = _peer.BaseUrl, token = Token }, cookie);

        added.StatusCode.ShouldBe(HttpStatusCode.Created);
        added.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var body = await added.Content.ReadAsStringAsync();
        body.ShouldNotContain(Token);
        var connection = JsonDocument.Parse(body).RootElement;
        connection.GetProperty("displaySuffix").GetString().ShouldBe("WXYZ");
        connection.GetProperty("lastStatus").GetString().ShouldBe("Ok");
        connection.GetProperty("serverName").GetString().ShouldBe(McpPeerHost.ServerName);
        connection.GetProperty("toolCounts").GetProperty("new").GetInt32().ShouldBe(2);
        var id = connection.GetProperty("id").GetString();

        var tools = (await Json(await _host.GetAsync($"/api/mcp-client/connections/{id}/tools", cookie))).EnumerateArray().ToList();
        tools.ShouldAllBe(tool => tool.GetProperty("state").GetString() == "New" && tool.GetProperty("effectivePolicy").GetString() == "Off");
        var read = tools.Single(tool => tool.GetProperty("name").GetString() == McpPeerHost.ReadToolName);
        var write = tools.Single(tool => tool.GetProperty("name").GetString() == McpPeerHost.WriteToolName);
        var readId = read.GetProperty("id").GetString();

        var stale = await _host.SendAsync(HttpMethod.Put, $"/api/mcp-client/tools/{readId}/policy", new { policy = "Allowed", fingerprint = new string('0', 64) }, cookie);
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await Json(stale)).GetProperty("title").GetString().ShouldBe(McpClientEndpointTexts.ToolChangedMeanwhile);
        (await _host.SendAsync(HttpMethod.Put, $"/api/mcp-client/tools/{write.GetProperty("id").GetString()}/policy",
            new { policy = "Allowed", fingerprint = write.GetProperty("seenFingerprint").GetString() }, cookie)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _host.SendAsync(HttpMethod.Put, $"/api/mcp-client/tools/{readId}/policy",
            new { policy = "Allowed", fingerprint = read.GetProperty("seenFingerprint").GetString() }, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var test = await Json(await _host.PostAsync($"/api/mcp-client/connections/{id}/test", null, cookie));
        test.GetProperty("status").GetString().ShouldBe("Ok");
        var audit = await Json(await _host.GetAsync("/api/mcp-client/audit?page=1&pageSize=50", cookie));
        audit.GetProperty("total").GetInt32().ShouldBe(4);
        var kinds = audit.GetProperty("items").EnumerateArray().Select(item => (item.GetProperty("kind").GetString(), Outcome(item))).ToList();
        kinds.ShouldContain(("Test", "Ok"));
        kinds.ShouldContain(("ConnectionAdded", null));
        (await _host.GetAsync("/api/mcp-client/audit?page=0", cookie)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _host.GetAsync("/api/mcp-client/audit?pageSize=101", cookie)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _host.GetAsync("/api/mcp-client/audit?page=2147483647&pageSize=100", cookie)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task A_connection_that_stays_inside_is_switched_on_from_the_own_page_and_off_from_the_frame()
    {
        const string Frame = "http://localhost:5600";
        var cookie = await _host.SetUpOwnerAsync();
        var path = "/api/mcp-client/connections/" + (await Json(await Add(cookie, "peer", Token))).GetProperty("id").GetString();
        (await _host.SendAsync(HttpMethod.Put, path, new { name = "Peer", enabled = true, reachesOutside = false }, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        // Set after the host was built: what is asked here is the check inside the route.
        _host.App.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Hosting.FrameOrigins = [Frame];

        (await SwitchAsync(false, Frame)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var refused = await SwitchAsync(true, Frame);
        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        refused.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.OwnPageValue]);
        (await SwitchAsync(true, "http://localhost")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        Task<HttpResponseMessage> SwitchAsync(bool enabled, string origin)
        {
            var request = new HttpRequestMessage(HttpMethod.Put, path) { Content = JsonContent.Create(new { name = "Peer", enabled }) };
            request.Headers.Add("Cookie", cookie);
            request.Headers.Add("Origin", origin);
            return _host.Client.SendAsync(request);
        }
    }

    [Test]
    public async Task Field_refusals_the_limit_and_a_new_address()
    {
        var cookie = await _host.SetUpOwnerAsync();
        (await Problem(await Add(cookie, "Bad", Token))).ShouldContain("Key");
        (await Problem(await Add(cookie, "peer", Token, "http://192.168.1.4/mcp"))).ShouldContain("BaseUrl");
        (await Problem(await Add(cookie, "peer", "short"))).ShouldContain("Token");
        var id = (await Json(await Add(cookie, "peer", Token))).GetProperty("id").GetString();
        (await Problem(await Add(cookie, "peer", Token))).ShouldContain("Key");
        (await Add(cookie, "two", Token)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await Add(cookie, "three", Token)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await _host.SendAsync(HttpMethod.Put, $"/api/mcp-client/connections/{id}/endpoint", new { baseUrl = "http://127.0.0.1:5999/mcp" }, cookie))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _host.SendAsync(HttpMethod.Put, $"/api/mcp-client/connections/{id}/endpoint", new { baseUrl = "http://127.0.0.1:5999/mcp", token = "new_token_long_1234" }, cookie))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _host.SendAsync(HttpMethod.Put, $"/api/mcp-client/connections/{id}/token", new { token = "next_token_long_5678" }, cookie))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _host.SendAsync(HttpMethod.Put, $"/api/mcp-client/connections/{id}", new { name = "Renamed", enabled = false }, cookie))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var listed = (await Json(await _host.GetAsync("/api/mcp-client/connections", cookie))).EnumerateArray().First(item => item.GetProperty("id").GetString() == id);
        listed.GetProperty("displaySuffix").GetString().ShouldBe("5678");
        listed.GetProperty("enabled").GetBoolean().ShouldBeFalse();
        (await _host.SendAsync(HttpMethod.Delete, $"/api/mcp-client/connections/{id}", cookie: cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _host.SendAsync(HttpMethod.Delete, $"/api/mcp-client/connections/{id}", cookie: cookie)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_fresh_owner_switches_the_guard_off_and_the_log_says_so()
    {
        var cookie = await _host.SetUpOwnerAsync();
        var id = (await Json(await Add(cookie, "peer", Token))).GetProperty("id").GetString();

        (await _host.SendAsync(HttpMethod.Put, $"/api/mcp-client/connections/{id}", new { name = "Peer", enabled = true, reachesOutside = false }, cookie))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var listed = (await Json(await _host.GetAsync("/api/mcp-client/connections", cookie))).EnumerateArray().Single();
        listed.GetProperty("reachesOutside").GetBoolean().ShouldBeFalse();
        var audit = await Json(await _host.GetAsync("/api/mcp-client/audit?page=1&pageSize=50", cookie));
        audit.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("kind").GetString()).ShouldContain("OutwardSwitchedOff");
    }

    [Test]
    public async Task No_cookie_a_stale_session_and_a_recovery_session()
    {
        (await _host.GetAsync("/api/mcp-client/connections")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var cookie = await _host.SetUpOwnerAsync();
        var id = (await Json(await Add(cookie, "peer", Token))).GetProperty("id").GetString();
        _time.Advance(TimeSpan.FromMinutes(OwnerSessionDefaults.FreshMinutes + 1));
        var stale = await Add(cookie, "two", Token);
        stale.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        stale.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.HeaderValue]);
        (await _host.SendAsync(HttpMethod.Put, $"/api/mcp-client/connections/{id}/token", new { token = "next_token_long_5678" }, cookie))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await _host.SendAsync(HttpMethod.Put, $"/api/mcp-client/connections/{id}", new { name = "Still mine", enabled = true }, cookie))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var inside = await _host.SendAsync(HttpMethod.Put, $"/api/mcp-client/connections/{id}", new { name = "Still mine", enabled = true, reachesOutside = false }, cookie);
        inside.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        inside.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.HeaderValue]);
        (await _host.SendAsync(HttpMethod.Put, $"/api/mcp-client/connections/{id}", new { name = "Still mine", enabled = true, reachesOutside = true }, cookie))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var tool = (await Json(await _host.GetAsync($"/api/mcp-client/connections/{id}/tools", cookie))).EnumerateArray().First();
        var enable = await _host.SendAsync(HttpMethod.Put, $"/api/mcp-client/tools/{tool.GetProperty("id").GetString()}/policy",
            new { policy = "Confirm", fingerprint = tool.GetProperty("seenFingerprint").GetString() }, cookie);
        enable.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        enable.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.HeaderValue]);
        (await _host.SendAsync(HttpMethod.Put, $"/api/mcp-client/tools/{tool.GetProperty("id").GetString()}/policy", new { policy = "Off" }, cookie))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using (var context = TestDatabase.CreateMcpClientContext())
        {
            await context.Set<OwnerSession>().ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RecoveryRestricted, true));
        }

        foreach (var path in new[] { "/api/mcp-client/settings", "/api/mcp-client/connections", $"/api/mcp-client/connections/{id}/tools", "/api/mcp-client/audit" })
        {
            (await _host.GetAsync(path, cookie)).StatusCode.ShouldBe(HttpStatusCode.OK, path);
        }

        foreach (var (method, path) in new[]
                 {
                     (HttpMethod.Put, $"/api/mcp-client/connections/{id}"), (HttpMethod.Delete, $"/api/mcp-client/connections/{id}"),
                     (HttpMethod.Post, $"/api/mcp-client/connections/{id}/test"), (HttpMethod.Post, $"/api/mcp-client/connections/{id}/tools/refresh"),
                     (HttpMethod.Put, $"/api/mcp-client/tools/{Guid.NewGuid()}/policy"),
                 })
        {
            var refused = await _host.SendAsync(method, path, method == HttpMethod.Put ? new { name = "x", enabled = true } : null, cookie);
            refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
            refused.Headers.GetValues(KcRecoveryRestriction.HeaderName).ShouldBe([KcRecoveryRestriction.HeaderValue]);
        }
    }

    [Test]
    public void Every_route_is_gated()
    {
        var endpoints = _host.App.Services.GetRequiredService<EndpointDataSource>().Endpoints;

        KcRecoveryRestriction.Ungated(endpoints, KcAuthOptions.DefaultSchemeName).ShouldNotContain(key => key.Contains("api/mcp-client"));
        endpoints.OfType<RouteEndpoint>().Count(endpoint => endpoint.RoutePattern.RawText!.StartsWith("api/mcp-client", StringComparison.Ordinal)).ShouldBe(12);
    }

    [Test]
    public async Task Mapping_without_the_area_stops()
    {
        await using var host = await AuthTestHost.StartAsync();

        Should.Throw<InvalidOperationException>(() => host.App.MapCogiArtCommonMcpClient()).Message.ShouldBe(KcMcpClientOptions.AreaNotEnabledMessage);
    }

    private Task<HttpResponseMessage> Add(string cookie, string key, string token, string? url = null) =>
        _host.PostAsync("/api/mcp-client/connections", new { key, name = "Peer", baseUrl = url ?? _peer.BaseUrl, token }, cookie);

    private static async Task<string> Problem(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        return string.Join(",", (await Json(response)).GetProperty("errors").EnumerateObject().Select(error => error.Name));
    }

    private static string? Outcome(JsonElement item) =>
        item.GetProperty("outcome").ValueKind == JsonValueKind.Null ? null : item.GetProperty("outcome").GetString();

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
}
