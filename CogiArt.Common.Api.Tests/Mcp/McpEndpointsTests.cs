// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// <c>MapCogiArtCommonMcp</c>: refused with the area off and for the MCP scheme as owner scheme; the owner's token routes accept only the
/// owner's scheme (never an MCP token), create a token once with no-store, list without secrets, revoke idempotently and only visible
/// tokens, and hand each route to the app's callback with its kind; the MCP route answers only POST with a token, refuses an origin, a
/// large body, a revoked token and calls over the per-token and the global limit, and marks every answer no-store.
/// </summary>
[TestFixture]
[NonParallelizable]
public class McpEndpointsTests
{
    private const string Owner = "7";
    private const string OtherOwner = "8";
    private const string ThirdOwner = "9";
    private const string ListTools = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\"}";
    private const string Initialize =
        "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-06-18\",\"capabilities\":{},\"clientInfo\":{\"name\":\"t\",\"version\":\"1\"}}}";

    private WebApplication? _app;
    private HttpClient _client = null!;
    private readonly List<(string Pattern, string Method, KcEndpointKind Kind)> _configured = [];

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _configured.Clear();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client?.Dispose();
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    [Test]
    public async Task Mapping_with_the_area_off_is_refused()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddDbContext<PreferencesOnlyTestDbContext>(options =>
            options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        builder.Services.AddCogiArtCommon<PreferencesOnlyTestDbContext>(options => options.Speech.Enabled = false);
        await using var app = builder.Build();

        Should.Throw<InvalidOperationException>(() => app.MapCogiArtCommonMcp(TestOwnerAuthenticationHandler.SchemeName))
            .Message.ShouldBe(KcMcpOptions.AreaNotEnabledMessage);
    }

    [TestCase(CogiArt.Common.Api.Mcp.Auth.KcMcpAuthentication.SchemeName)]
    [TestCase("")]
    [TestCase("  ")]
    public async Task The_mcp_scheme_or_no_scheme_as_owner_scheme_is_refused(string scheme)
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => McpTestHost.StartAsync(app => app.MapCogiArtCommonMcp(scheme)));

        failure.Message.ShouldBe(McpEndpoints.OwnerSchemeIsMcpSchemeMessage);
    }

    [Test]
    public void Pinning_to_no_scheme_is_refused() =>
        Should.Throw<ArgumentException>(() => new RouteHandlerBuilderStub().RequireScheme(" "))
            .Message.ShouldStartWith(KcEndpointAuthorization.MissingSchemeMessage);

    [Test]
    public async Task Every_owner_route_is_handed_to_the_callback_with_its_kind()
    {
        await StartAsync();

        _configured.Select(entry => (entry.Pattern, entry.Method, entry.Kind)).ShouldBe(
            [
                (McpRoutes.Settings, "GET", KcEndpointKind.Read),
                (McpRoutes.Tokens, "GET", KcEndpointKind.Read),
                (McpRoutes.Tokens, "POST", KcEndpointKind.SecretWrite),
                (McpRoutes.Token, "DELETE", KcEndpointKind.Destructive),
            ],
            ignoreOrder: true);
    }

    [Test]
    public async Task A_created_token_is_answered_once_with_no_store_and_listed_without_secrets()
    {
        await StartAsync();

        using var created = await OwnerAsync(HttpMethod.Post, McpRoutes.Tokens, Owner, new { label = "Laptop", scope = "all" });

        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        created.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var token = (await created.Content.ReadFromJsonAsync<McpTokenCreated>()).ShouldNotBeNull();
        token.Token.ShouldStartWith(KcMcpOptionsTests.ValidPrefix);
        using var list = await OwnerAsync(HttpMethod.Get, McpRoutes.Tokens, Owner);
        var listText = await list.Content.ReadAsStringAsync();
        listText.ShouldContain(token.Id.ToString());
        listText.ShouldNotContain(token.Token);
        listText.ShouldNotContain(McpTokenGenerator.Hash(token.Token));
        list.Headers.CacheControl!.NoStore.ShouldBeTrue();
    }

    [Test]
    public async Task The_settings_name_route_server_prefix_and_scopes()
    {
        await StartAsync();

        using var response = await OwnerAsync(HttpMethod.Get, McpRoutes.Settings, Owner);

        var settings = (await response.Content.ReadFromJsonAsync<McpSettingsSummary>()).ShouldNotBeNull();
        settings.Route.ShouldBe("/mcp");
        settings.ServerName.ShouldBe(KcMcpOptionsTests.ValidServerName);
        settings.TokenPrefix.ShouldBe(KcMcpOptionsTests.ValidPrefix);
        settings.Scopes.ShouldBe(["work", "all"]);
        settings.DefaultScope.ShouldBe("work");
        settings.TokenLifetimeDays.ShouldBe(90);
    }

    [Test]
    public async Task Without_confirm_scopes_and_counter_the_settings_carry_none_and_the_list_no_count()
    {
        await StartAsync();
        await CreateAsync(Owner);

        using var settings = await OwnerAsync(HttpMethod.Get, McpRoutes.Settings, Owner);
        var summary = (await settings.Content.ReadFromJsonAsync<McpSettingsSummary>()).ShouldNotBeNull();
        summary.ConfirmScopes.ShouldBeEmpty();
        summary.CallCountWindowDays.ShouldBeNull();
        using var list = await OwnerAsync(HttpMethod.Get, McpRoutes.Tokens, Owner);
        (await list.Content.ReadFromJsonAsync<List<McpTokenSummary>>()).ShouldNotBeNull().Single().CallCount.ShouldBeNull();
    }

    [Test]
    public async Task A_confirm_scope_needs_confirmed_true_and_other_scopes_do_not()
    {
        await StartAsync(options => options.ConfirmScopes = ["all"]);

        using var settings = await OwnerAsync(HttpMethod.Get, McpRoutes.Settings, Owner);
        (await settings.Content.ReadFromJsonAsync<McpSettingsSummary>()).ShouldNotBeNull().ConfirmScopes.ShouldBe(["all"]);
        using var unconfirmed = await OwnerAsync(HttpMethod.Post, McpRoutes.Tokens, Owner, new { label = "Laptop", scope = "all" });
        unconfirmed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await unconfirmed.Content.ReadAsStringAsync()).ShouldContain(McpEndpointTexts.ConfirmationKey);
        using var falsy = await OwnerAsync(HttpMethod.Post, McpRoutes.Tokens, Owner, new { label = "Laptop", scope = "all", confirmed = false });
        falsy.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var list = await OwnerAsync(HttpMethod.Get, McpRoutes.Tokens, Owner);
        (await list.Content.ReadFromJsonAsync<List<McpTokenSummary>>()).ShouldNotBeNull().ShouldBeEmpty();
        using var confirmed = await OwnerAsync(HttpMethod.Post, McpRoutes.Tokens, Owner, new { label = "Laptop", scope = "all", confirmed = true });
        confirmed.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await confirmed.Content.ReadFromJsonAsync<McpTokenCreated>()).ShouldNotBeNull().Scope.ShouldBe("all");
        using var plain = await OwnerAsync(HttpMethod.Post, McpRoutes.Tokens, Owner, new { label = "Phone" });
        plain.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task An_app_call_counter_fills_the_window_and_each_count()
    {
        var counter = new FixedCallCounter();
        await StartAsync(services: services => services.AddSingleton<IMcpTokenCallCounter>(counter));
        var counted = await CreateAsync(Owner);
        await CreateAsync(Owner);
        counter.Counts[counted.Id] = 12;

        using var settings = await OwnerAsync(HttpMethod.Get, McpRoutes.Settings, Owner);
        (await settings.Content.ReadFromJsonAsync<McpSettingsSummary>()).ShouldNotBeNull().CallCountWindowDays.ShouldBe(FixedCallCounter.Days);
        using var list = await OwnerAsync(HttpMethod.Get, McpRoutes.Tokens, Owner);
        var tokens = (await list.Content.ReadFromJsonAsync<List<McpTokenSummary>>()).ShouldNotBeNull();
        tokens.Single(token => token.Id == counted.Id).CallCount.ShouldBe(12);
        tokens.Single(token => token.Id != counted.Id).CallCount.ShouldBe(0);
        counter.Asked.ShouldBe(tokens.Select(token => token.Id).ToList(), ignoreOrder: true);
    }

    [Test]
    public async Task A_failing_call_counter_leaves_the_list_without_counts()
    {
        await StartAsync(services: services => services.AddSingleton<IMcpTokenCallCounter>(new FailingCallCounter()));
        await CreateAsync(Owner);

        using var list = await OwnerAsync(HttpMethod.Get, McpRoutes.Tokens, Owner);

        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await list.Content.ReadFromJsonAsync<List<McpTokenSummary>>()).ShouldNotBeNull().Single().CallCount.ShouldBeNull();
    }

    [Test]
    public async Task A_call_counter_without_a_positive_window_reports_no_window_and_no_counts()
    {
        await StartAsync(services: services => services.AddSingleton<IMcpTokenCallCounter>(new FailingCallCounter(windowDays: 0)));
        await CreateAsync(Owner);

        using var settings = await OwnerAsync(HttpMethod.Get, McpRoutes.Settings, Owner);
        (await settings.Content.ReadFromJsonAsync<McpSettingsSummary>()).ShouldNotBeNull().CallCountWindowDays.ShouldBeNull();
        using var list = await OwnerAsync(HttpMethod.Get, McpRoutes.Tokens, Owner);
        (await list.Content.ReadFromJsonAsync<List<McpTokenSummary>>()).ShouldNotBeNull().Single().CallCount.ShouldBeNull();
    }

    [Test]
    public async Task An_mcp_token_opens_no_owner_route()
    {
        await StartAsync();
        var token = await CreateAsync(Owner);

        using var request = new HttpRequestMessage(HttpMethod.Get, McpRoutes.Tokens);
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token.Token}");
        using var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Without_the_owner_sign_in_the_token_routes_are_401()
    {
        await StartAsync();

        using var response = await OwnerAsync(HttpMethod.Get, McpRoutes.Tokens, null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [TestCase("", "Label")]
    [TestCase("ok", "Scope")]
    public async Task A_refused_input_names_its_field(string label, string field)
    {
        await StartAsync();

        using var response = await OwnerAsync(HttpMethod.Post, McpRoutes.Tokens, Owner, new { label, scope = field == "Scope" ? "private" : null });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain($"\"{field}\"");
    }

    [Test]
    public async Task Over_the_active_limit_is_409()
    {
        await StartAsync(options => options.MaxActiveTokensPerOwner = 1);
        await CreateAsync(Owner);

        using var response = await OwnerAsync(HttpMethod.Post, McpRoutes.Tokens, Owner, new { label = "second" });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task A_body_that_is_not_json_is_415()
    {
        await StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, McpRoutes.Tokens) { Content = new StringContent("label=x", Encoding.UTF8, "text/plain") };
        request.Headers.TryAddWithoutValidation(TestOwnerAuthenticationHandler.Header, Owner);

        using var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
    }

    [Test]
    public async Task Revoking_is_idempotent_unknown_and_foreign_tokens_are_404_and_stay_active()
    {
        await StartAsync();
        var mine = await CreateAsync(Owner);
        var theirs = await CreateAsync(OtherOwner);

        using var first = await OwnerAsync(HttpMethod.Delete, $"{McpRoutes.Tokens}/{mine.Id}", Owner);
        using var second = await OwnerAsync(HttpMethod.Delete, $"{McpRoutes.Tokens}/{mine.Id}", Owner);
        using var unknown = await OwnerAsync(HttpMethod.Delete, $"{McpRoutes.Tokens}/{Guid.NewGuid()}", Owner);
        using var foreign = await OwnerAsync(HttpMethod.Delete, $"{McpRoutes.Tokens}/{theirs.Id}", Owner);

        first.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        second.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        foreign.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        using var stillWorks = await McpAsync(ListTools, theirs.Token);
        stillWorks.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task The_mcp_route_answers_a_valid_token_with_no_store()
    {
        await StartAsync();
        var token = await CreateAsync(Owner);

        using var response = await McpAsync(ListTools, token.Token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        (await response.Content.ReadAsStringAsync()).ShouldContain("\"tools\"");
    }

    [TestCase("all", "[\"all\"]")]
    [TestCase(null, "[\"work\"]")]
    public async Task Initialize_reports_the_scopes_of_the_token_and_keeps_the_tools_capability(string? scope, string expected)
    {
        await StartAsync();
        using var created = await OwnerAsync(HttpMethod.Post, McpRoutes.Tokens, Owner, new { label = "probe", scope });
        var token = (await created.Content.ReadFromJsonAsync<McpTokenCreated>()).ShouldNotBeNull();

        using var response = await McpAsync(Initialize, token.Token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var capabilities = InitializeCapabilities(await response.Content.ReadAsStringAsync());
        capabilities["tools"].ShouldNotBeNull();
        capabilities["experimental"]!["cogiart-common/token-scope"]!["scopes"]!.ToJsonString().ShouldBe(expected);
    }

    [Test]
    public async Task Each_token_sees_its_own_scopes_on_the_same_server()
    {
        await StartAsync();
        using var first = await OwnerAsync(HttpMethod.Post, McpRoutes.Tokens, Owner, new { label = "one", scope = "all" });
        var all = (await first.Content.ReadFromJsonAsync<McpTokenCreated>()).ShouldNotBeNull();
        using var second = await OwnerAsync(HttpMethod.Post, McpRoutes.Tokens, Owner, new { label = "two", scope = "work" });
        var work = (await second.Content.ReadFromJsonAsync<McpTokenCreated>()).ShouldNotBeNull();

        using var a = await McpAsync(Initialize, all.Token);
        using var b = await McpAsync(Initialize, work.Token);
        using var c = await McpAsync(Initialize, all.Token);

        Scopes(await a.Content.ReadAsStringAsync()).ShouldBe("[\"all\"]");
        Scopes(await b.Content.ReadAsStringAsync()).ShouldBe("[\"work\"]");
        Scopes(await c.Content.ReadAsStringAsync()).ShouldBe("[\"all\"]");
    }

    private static string Scopes(string body) =>
        InitializeCapabilities(body)["experimental"]!["cogiart-common/token-scope"]!["scopes"]!.ToJsonString();

    private static System.Text.Json.Nodes.JsonNode InitializeCapabilities(string body)
    {
        var data = body.Split('\n').Single(line => line.StartsWith("data:", StringComparison.Ordinal))["data:".Length..];
        return System.Text.Json.Nodes.JsonNode.Parse(data)!["result"]!["capabilities"]!;
    }

    [Test]
    public async Task The_mcp_route_without_a_token_is_401()
    {
        await StartAsync();

        using var response = await McpAsync(ListTools, null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString().ShouldBe("Bearer");
    }

    [Test]
    public async Task An_owner_sign_in_does_not_open_the_mcp_route()
    {
        await StartAsync();
        using var request = McpRequest(ListTools, null);
        request.Headers.TryAddWithoutValidation(TestOwnerAuthenticationHandler.Header, Owner);

        using var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_revoked_token_is_401_on_the_next_call()
    {
        await StartAsync();
        var token = await CreateAsync(Owner);
        using var before = await McpAsync(ListTools, token.Token);
        using var revoke = await OwnerAsync(HttpMethod.Delete, $"{McpRoutes.Tokens}/{token.Id}", Owner);

        using var after = await McpAsync(ListTools, token.Token);

        before.StatusCode.ShouldBe(HttpStatusCode.OK);
        after.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_request_with_an_origin_is_403_even_with_a_valid_token()
    {
        await StartAsync();
        var token = await CreateAsync(Owner);
        using var request = McpRequest(ListTools, token.Token);
        request.Headers.TryAddWithoutValidation("Origin", "https://tool.example");

        using var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
    }

    [Test]
    public async Task An_allowed_origin_passes()
    {
        await StartAsync(options =>
        {
            options.OriginMode = McpOriginMode.AllowList;
            options.AllowedOrigins = ["https://tool.example"];
        });
        var token = await CreateAsync(Owner);
        using var request = McpRequest(ListTools, token.Token);
        request.Headers.TryAddWithoutValidation("Origin", "https://tool.example");

        using var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestCase("GET")]
    [TestCase("DELETE")]
    [TestCase("PUT")]
    public async Task Other_methods_are_405_with_allow_post(string method)
    {
        await StartAsync();

        using var response = await _client.SendAsync(new HttpRequestMessage(new HttpMethod(method), "/mcp"));

        response.StatusCode.ShouldBe(HttpStatusCode.MethodNotAllowed);
        response.Content.Headers.Allow.ShouldBe(["POST"]);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task The_token_state_is_a_string_whatever_the_app_json_options_say(bool camelCaseEnums)
    {
        await StartAsync(services: services =>
        {
            if (camelCaseEnums)
            {
                services.ConfigureHttpJsonOptions(json =>
                    json.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
            }
        });
        await CreateAsync(Owner);

        using var response = await OwnerAsync(HttpMethod.Get, McpRoutes.Tokens, Owner);
        using var list = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        list.RootElement[0].GetProperty("state").GetString().ShouldBe("Active");
    }

    [Test]
    public async Task Every_authorize_entry_of_the_area_names_its_scheme()
    {
        await StartAsync();

        var endpoints = _app!.Services.GetRequiredService<Microsoft.AspNetCore.Routing.EndpointDataSource>().Endpoints;
        var entries = endpoints.SelectMany(endpoint => endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
            .Select(data => (Name: endpoint.DisplayName, data.AuthenticationSchemes))).ToList();

        entries.ShouldNotBeEmpty();
        entries.Where(entry => string.IsNullOrWhiteSpace(entry.AuthenticationSchemes)).Select(entry => entry.Name).ShouldBeEmpty();
        McpGuardsOf(TestOwnerAuthenticationHandler.SchemeName).ShouldBeEmpty();
    }

    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public async Task A_post_that_is_not_json_is_415_with_or_without_token_and_fallback_policy(bool fallback, bool withToken)
    {
        await StartAsync(services: services =>
        {
            if (fallback)
            {
                services.AddAuthorization(authorization => authorization.FallbackPolicy =
                    new AuthorizationPolicyBuilder(TestOwnerAuthenticationHandler.SchemeName).RequireAuthenticatedUser().Build());
            }
        });
        var token = await CreateAsync(Owner);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp") { Content = new StringContent("x", Encoding.UTF8, "text/plain") };
        request.Headers.TryAddWithoutValidation("Accept", McpSdkFactsTests.BothAcceptTypes);
        if (withToken)
        {
            request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token.Token}");
        }

        using var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
    }

    [Test]
    public async Task A_post_without_content_type_is_415()
    {
        await StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp") { Content = new ByteArrayContent(Encoding.UTF8.GetBytes(ListTools)) };
        request.Headers.TryAddWithoutValidation("Accept", McpSdkFactsTests.BothAcceptTypes);

        using var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
    }

    [TestCase("GET")]
    [TestCase("DELETE")]
    public async Task With_an_app_fallback_policy_other_methods_are_still_405(string method)
    {
        await StartAsync(services: services => services.AddAuthorization(authorization =>
            authorization.FallbackPolicy = new AuthorizationPolicyBuilder(TestOwnerAuthenticationHandler.SchemeName).RequireAuthenticatedUser().Build()));

        using var response = await _client.SendAsync(new HttpRequestMessage(new HttpMethod(method), "/mcp"));

        response.StatusCode.ShouldBe(HttpStatusCode.MethodNotAllowed);
        response.Content.Headers.Allow.ShouldBe(["POST"]);
    }

    [Test]
    public async Task A_body_over_the_limit_is_413()
    {
        await StartAsync(options => options.MaxRequestBodyBytes = 200);
        var token = await CreateAsync(Owner);
        var large = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\",\"params\":{\"x\":\"" + new string('a', 300) + "\"}}";

        using var withLength = await McpAsync(large, token.Token);
        using var chunked = await _client.SendAsync(McpRequest(large, token.Token, chunked: true));

        withLength.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        chunked.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
    }

    [Test]
    public async Task A_small_chunked_body_passes()
    {
        await StartAsync();
        var token = await CreateAsync(Owner);

        using var response = await _client.SendAsync(McpRequest(ListTools, token.Token, chunked: true));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Calls_over_the_per_token_limit_are_429_and_another_token_still_works()
    {
        await StartAsync(options => options.Limits.CallsPerToken = 2);
        var token = await CreateAsync(Owner);
        var other = await CreateAsync(OtherOwner);

        using var first = await McpAsync(ListTools, token.Token);
        using var second = await McpAsync(ListTools, token.Token);
        using var third = await McpAsync(ListTools, token.Token);
        using var otherToken = await McpAsync(ListTools, other.Token);

        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        second.StatusCode.ShouldBe(HttpStatusCode.OK);
        third.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        third.Headers.CacheControl!.NoStore.ShouldBeTrue();
        otherToken.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Calls_over_the_global_limit_are_429_for_every_token()
    {
        await StartAsync(options =>
        {
            options.Limits.CallsPerToken = 1;
            options.Limits.CallsPerOwner = 1;
            options.Limits.CallsGlobal = 2;
        });
        var token = await CreateAsync(Owner);
        var other = await CreateAsync(OtherOwner);
        var third = await CreateAsync(ThirdOwner);

        using var first = await McpAsync(ListTools, token.Token);
        using var second = await McpAsync(ListTools, other.Token);
        using var refused = await McpAsync(ListTools, third.Token);

        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        second.StatusCode.ShouldBe(HttpStatusCode.OK);
        refused.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Test]
    public async Task Calls_over_the_per_owner_limit_are_429_for_every_token_of_that_owner_only()
    {
        await StartAsync(options =>
        {
            options.Limits.CallsPerToken = 2;
            options.Limits.CallsPerOwner = 3;
            options.Limits.CallsGlobal = 10;
        });
        var first = await CreateAsync(Owner);
        var second = await CreateAsync(Owner);
        var other = await CreateAsync(OtherOwner);

        using var one = await McpAsync(ListTools, first.Token);
        using var two = await McpAsync(ListTools, first.Token);
        using var three = await McpAsync(ListTools, second.Token);
        using var four = await McpAsync(ListTools, second.Token);
        using var otherOwner = await McpAsync(ListTools, other.Token);

        three.StatusCode.ShouldBe(HttpStatusCode.OK);
        four.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        otherOwner.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_batch_is_refused_and_counts_as_one_call()
    {
        await StartAsync(options => options.Limits.CallsPerToken = 2);
        var token = await CreateAsync(Owner);

        using var batch = await McpAsync("[" + ListTools + "," + ListTools + "," + ListTools + "]", token.Token);
        using var single = await McpAsync(ListTools, token.Token);

        batch.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        single.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private IReadOnlyList<string> McpGuardsOf(string ownerScheme) =>
        CogiArt.Common.Api.Mcp.Guards.McpGuards.EndpointViolations(_app!.Services, ownerScheme);

    private async Task StartAsync(Action<KcMcpOptions>? configure = null, Action<IServiceCollection>? services = null)
    {
        _app = await McpTestHost.StartAsync(
            app => app.MapCogiArtCommonMcp(TestOwnerAuthenticationHandler.SchemeName, (builder, kind) =>
                builder.Add(endpoint =>
                {
                    var route = (Microsoft.AspNetCore.Routing.RouteEndpointBuilder)endpoint;
                    var method = endpoint.Metadata.OfType<Microsoft.AspNetCore.Routing.HttpMethodMetadata>().Single().HttpMethods.Single();
                    _configured.Add((route.RoutePattern.RawText!, method, kind));
                })),
            options =>
            {
                options.Scopes = ["work", "all"];
                options.DefaultScope = "work";
                configure?.Invoke(options);
            },
            services);
        _client = _app.GetTestClient();
    }

    private async Task<McpTokenCreated> CreateAsync(string owner)
    {
        using var response = await OwnerAsync(HttpMethod.Post, McpRoutes.Tokens, owner, new { label = "probe" });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<McpTokenCreated>()).ShouldNotBeNull();
    }

    private async Task<HttpResponseMessage> OwnerAsync(HttpMethod method, string path, string? owner, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (owner is not null)
        {
            request.Headers.TryAddWithoutValidation(TestOwnerAuthenticationHandler.Header, owner);
        }

        return await _client.SendAsync(request);
    }

    private Task<HttpResponseMessage> McpAsync(string body, string? token) => _client.SendAsync(McpRequest(body, token));

    private static HttpRequestMessage McpRequest(string body, string? token, bool chunked = false)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = chunked
                ? new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(body)))
                : new StringContent(body, Encoding.UTF8, "application/json"),
        };
        if (chunked)
        {
            request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
        }

        request.Headers.TryAddWithoutValidation("Accept", McpSdkFactsTests.BothAcceptTypes);
        if (token is not null)
        {
            request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token}");
        }

        return request;
    }

    private sealed class FixedCallCounter : IMcpTokenCallCounter
    {
        public const int Days = 30;

        public Dictionary<Guid, int> Counts { get; } = [];

        public List<Guid> Asked { get; } = [];

        public int WindowDays => Days;

        public Task<IReadOnlyDictionary<Guid, int>> CountAsync(IReadOnlyCollection<Guid> tokenIds, CancellationToken cancellationToken)
        {
            Asked.Clear();
            Asked.AddRange(tokenIds);
            return Task.FromResult<IReadOnlyDictionary<Guid, int>>(new Dictionary<Guid, int>(Counts));
        }
    }

    private sealed class FailingCallCounter(int windowDays = FixedCallCounter.Days) : IMcpTokenCallCounter
    {
        public int WindowDays => windowDays;

        public Task<IReadOnlyDictionary<Guid, int>> CountAsync(IReadOnlyCollection<Guid> tokenIds, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("counter down");
    }

    private sealed class RouteHandlerBuilderStub : Microsoft.AspNetCore.Builder.IEndpointConventionBuilder
    {
        public void Add(Action<EndpointBuilder> convention)
        {
        }
    }
}
