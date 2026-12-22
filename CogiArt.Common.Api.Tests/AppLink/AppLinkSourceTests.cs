// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

[TestFixture]
[NonParallelizable]
public class AppLinkSourceTests
{
    private const string ApiKey = "sk-test-shared-0123456789";

    private readonly FakeSharedProviders _providers = new();
    private readonly LogCapture _logs = new();
    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
    private WebApplication _app = null!;
    private HttpClient _linked = null!;
    private HttpClient _owner = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _providers.Providers.Clear();
        _providers.Locked = false;
        _providers.Providers.Add(FakeSharedProviders.Provider("openai", ApiKey, models: FakeSharedProviders.Model("gpt")));
        _providers.DefaultModelId = "gpt";
        _app = await AppLinkSourceHost.StartAsync(_providers, _logs, _time);
        _linked = _app.GetTestClient();
        _owner = _app.GetTestClient();
        _owner.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
    }

    [TearDown]
    public async Task TearDown()
    {
        _linked.Dispose();
        _owner.Dispose();
        await _app.DisposeAsync();
    }

    [Test]
    public async Task A_code_connects_one_app_which_reads_the_providers_sealed()
    {
        var code = await CreateCodeAsync();
        AppLinkCode.Parse(code)!.Address.ShouldBe(AppLinkSourceHost.SourceAddress);
        var app = await LinkedAppProbe.ConnectAsync(_linked, code);

        var (answer, _, body) = await app.FetchAsync(_linked);

        answer.State.ShouldBe(AppLinkAnswerStates.Content);
        var provider = answer.Content!.Providers.ShouldHaveSingleItem();
        provider.ApiKey.ShouldBe(ApiKey);
        provider.Models.ShouldHaveSingleItem().ModelId.ShouldBe("gpt");
        answer.Content.DefaultModelId.ShouldBe("gpt");
        body.ShouldNotContain(ApiKey);
        var list = await ListAsync();
        var client = list.GetProperty("clients").EnumerateArray().ShouldHaveSingleItem();
        client.GetProperty("label").GetString().ShouldBe(LinkedAppProbe.AppName);
        client.GetProperty("state").GetString().ShouldBe(nameof(AppLinkClientState.Active));

        var stored = await StoredAsync();
        stored.CodeHash.ShouldBeNull();
        stored.ProtectedCodeSecret.ShouldBeNull();
        stored.TokenHash.ShouldNotBe(app.Token);
        stored.ProtectedLinkKey.ShouldNotBe(Convert.ToBase64String(app.LinkKey));
    }

    [Test]
    public async Task Held_content_answers_unchanged_and_a_changed_key_answers_content()
    {
        var app = await LinkedAppProbe.ConnectAsync(_linked, await CreateCodeAsync());
        var first = await app.FetchAsync(_linked);

        var second = await app.FetchAsync(_linked, first.Answer.ContentTag);
        second.Answer.State.ShouldBe(AppLinkAnswerStates.Unchanged);
        second.Answer.Content.ShouldBeNull();
        second.Plain.ShouldNotContain(ApiKey);

        _providers.Providers[0] = FakeSharedProviders.Provider("openai", "sk-test-rotated", models: FakeSharedProviders.Model("gpt"));
        var third = await app.FetchAsync(_linked, first.Answer.ContentTag);
        third.Answer.State.ShouldBe(AppLinkAnswerStates.Content);
        third.Answer.ContentTag.ShouldNotBe(first.Answer.ContentTag);
    }

    [Test]
    public async Task A_code_works_once()
    {
        var code = await CreateCodeAsync();
        await LinkedAppProbe.ConnectAsync(_linked, code);

        (await ExchangeAsync(AppLinkCode.Parse(code)!)).ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task An_expired_code_is_refused_and_its_row_removed()
    {
        var code = await CreateCodeAsync();
        _time.Advance(AppLinkLimits.CodeLifetime + TimeSpan.FromSeconds(1));

        (await ExchangeAsync(AppLinkCode.Parse(code)!)).ShouldBe(HttpStatusCode.NotFound);

        (await ListAsync()).GetProperty("clients").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task Of_two_exchanges_at_once_one_wins()
    {
        var code = AppLinkCode.Parse(await CreateCodeAsync())!;

        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => ExchangeAsync(code)));

        results.Count(status => status == HttpStatusCode.OK).ShouldBe(1);
        results.Count(status => status == HttpStatusCode.NotFound).ShouldBe(1);
    }

    [Test]
    public async Task A_wrong_proof_is_refused_and_does_not_consume_the_code()
    {
        var code = await CreateCodeAsync();
        var parsed = AppLinkCode.Parse(code)!;
        var wrong = parsed.Secret.ToArray();
        wrong[0] ^= 1;
        var (request, keyPair) = LinkedAppProbe.Request(parsed, wrong);
        keyPair.Dispose();

        using var refused = await _linked.PostAsJsonAsync(AppLinkRoutes.Exchange, request);

        refused.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await LinkedAppProbe.ConnectAsync(_linked, code);
    }

    [Test]
    public async Task A_new_code_replaces_the_waiting_one()
    {
        var first = await CreateCodeAsync();
        var second = await CreateCodeAsync();

        (await ExchangeAsync(AppLinkCode.Parse(first)!)).ShouldBe(HttpStatusCode.NotFound);
        (await ExchangeAsync(AppLinkCode.Parse(second)!)).ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_revoked_app_gets_the_sealed_revocation_and_nothing_else()
    {
        var app = await LinkedAppProbe.ConnectAsync(_linked, await CreateCodeAsync());
        using var revoked = await _owner.DeleteAsync($"api/app-link/clients/{app.LinkId}");
        revoked.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var (answer, plain, _) = await app.FetchAsync(_linked);

        answer.State.ShouldBe(AppLinkAnswerStates.Revoked);
        answer.Content.ShouldBeNull();
        plain.ShouldNotContain(ApiKey);
    }

    [Test]
    public async Task A_revoked_link_is_kept_for_a_year_and_then_removed()
    {
        var app = await LinkedAppProbe.ConnectAsync(_linked, await CreateCodeAsync());
        using var revoked = await _owner.DeleteAsync($"api/app-link/clients/{app.LinkId}");

        _time.Advance(AppLinkLimits.RevokedRetention - TimeSpan.FromDays(1));
        (await ListAsync()).GetProperty("clients").GetArrayLength().ShouldBe(1);
        (await app.FetchAsync(_linked)).Answer.State.ShouldBe(AppLinkAnswerStates.Revoked);

        _time.Advance(TimeSpan.FromDays(2));
        (await ListAsync()).GetProperty("clients").GetArrayLength().ShouldBe(0);
        (await FetchStatusAsync(app.Token)).ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Only_the_link_token_opens_the_section_and_it_opens_nothing_else()
    {
        var app = await LinkedAppProbe.ConnectAsync(_linked, await CreateCodeAsync());
        var mcpToken = McpTokenOf("kcm_");

        (await FetchStatusAsync(null)).ShouldBe(HttpStatusCode.Unauthorized);
        (await FetchStatusAsync(mcpToken)).ShouldBe(HttpStatusCode.Unauthorized);
        (await FetchStatusAsync(McpTokenOf(KcAppLinkOptions.DefaultTokenPrefix))).ShouldBe(HttpStatusCode.Unauthorized);
        using var ownerFetch = await _owner.SendAsync(LinkedAppProbe.FetchRequest(null, LinkedAppProbe.NewRequestNumber()));
        ownerFetch.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using var request = new HttpRequestMessage(HttpMethod.Get, AppLinkRoutes.Clients);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", app.Token);
        using var clients = await _linked.SendAsync(request);
        clients.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_request_with_an_origin_is_refused_on_both_routes()
    {
        var code = await CreateCodeAsync();
        var (request, keyPair) = LinkedAppProbe.Request(AppLinkCode.Parse(code)!);
        keyPair.Dispose();
        using var exchange = new HttpRequestMessage(HttpMethod.Post, AppLinkRoutes.Exchange) { Content = JsonContent.Create(request) };
        exchange.Headers.Add("Origin", "https://source.example.com");
        using var refused = await _linked.SendAsync(exchange);
        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var app = await LinkedAppProbe.ConnectAsync(_linked, code);
        using var fetch = LinkedAppProbe.FetchRequest(app.Token, LinkedAppProbe.NewRequestNumber());
        fetch.Headers.Add("Origin", "https://source.example.com");
        using var response = await _linked.SendAsync(fetch);
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task A_request_without_a_fresh_number_of_the_right_length_is_refused()
    {
        var app = await LinkedAppProbe.ConnectAsync(_linked, await CreateCodeAsync());

        using var response = await _linked.SendAsync(LinkedAppProbe.FetchRequest(app.Token, new byte[8]));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Providers_that_only_work_on_the_source_do_not_travel()
    {
        _providers.Providers.AddRange(
        [
            FakeSharedProviders.Provider("ollama", null, "http://localhost:11434/v1/", requiresApiKey: false),
            FakeSharedProviders.Provider("lan", "sk-test-lan", "https://192.168.1.20/v1/"),
            FakeSharedProviders.Provider("v6", "sk-test-v6", "https://[fd00::1]/v1/"),
            FakeSharedProviders.Provider("single", "sk-test-single", "https://modelbox/v1/"),
            FakeSharedProviders.Provider("off", "sk-test-off", isEnabled: false),
            FakeSharedProviders.Provider("empty", null),
        ]);
        var app = await LinkedAppProbe.ConnectAsync(_linked, await CreateCodeAsync());

        var (answer, plain, _) = await app.FetchAsync(_linked);

        answer.Content!.Providers.Select(provider => provider.ProviderId).ShouldBe(["openai"]);
        answer.Content.OnlyAtSource.ShouldBe(["lan name", "ollama name", "single name", "v6 name"], ignoreOrder: true);
        plain.ShouldNotContain("sk-test-lan");
        plain.ShouldNotContain("sk-test-off");
    }

    [Test]
    public async Task Locked_provider_settings_refuse_a_new_code()
    {
        _providers.Locked = true;

        using var response = await _owner.PostAsync(AppLinkRoutes.Codes, null);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).ShouldContain(AppLinkErrorTexts.SettingsLockedTitle);
        (await ListAsync()).GetProperty("locked").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task The_owner_routes_need_the_owner()
    {
        using var list = await _linked.GetAsync(AppLinkRoutes.Clients);
        using var code = await _linked.PostAsync(AppLinkRoutes.Codes, null);
        using var revoke = await _linked.DeleteAsync($"api/app-link/clients/{Guid.NewGuid()}");
        using var unknown = await _owner.DeleteAsync($"api/app-link/clients/{Guid.NewGuid()}");

        list.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        code.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        revoke.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task No_key_code_secret_or_token_shows_in_an_answer_or_a_log()
    {
        var code = await CreateCodeAsync();
        var secret = Base64Url.EncodeToString(AppLinkCode.Parse(code)!.Secret);
        var app = await LinkedAppProbe.ConnectAsync(_linked, code);
        var (_, _, body) = await app.FetchAsync(_linked);
        var list = (await ListAsync()).GetRawText();
        using var revoked = await _owner.DeleteAsync($"api/app-link/clients/{app.LinkId}");

        SecretLeakScan.FindLeak(
            [
                ("api key", ApiKey), ("code secret", secret), ("token", app.Token),
                ("link key", Base64Url.EncodeToString(app.LinkKey)),
            ],
            [("code", code)],
            [app.ExchangeBody, body, list],
            _logs.Entries).ShouldBeNull();
    }

    [Test]
    public void The_start_needs_an_address_a_name_a_purpose_and_the_reader()
    {
        Should.Throw<OptionsValidationException>(() => AppLinkSourceHost.StartAsync(
            _providers, configure: options => options.AppLink.SourceAddress = "http://source.example.com")
            .GetAwaiter().GetResult()).Message.ShouldContain(KcAppLinkOptions.InvalidSourceAddressMessage);
        Should.Throw<OptionsValidationException>(() => AppLinkSourceHost.StartAsync(
            _providers, configure: options => options.AppLink.SecretPurpose = " ").GetAwaiter().GetResult())
            .Message.ShouldContain(KcAppLinkOptions.MissingSecretPurposeMessage);
        Should.Throw<OptionsValidationException>(() => AppLinkSourceHost.StartAsync(
            _providers, configure: options => options.AppLink.SourceName = string.Empty).GetAwaiter().GetResult())
            .Message.ShouldContain(KcAppLinkOptions.MissingSourceNameMessage);
    }

    private static string McpTokenOf(string prefix) => Core.Tokens.KcTokenGenerator.Generate(prefix).PlainKey;

    private async Task<string> CreateCodeAsync()
    {
        using var response = await _owner.PostAsync(AppLinkRoutes.Codes, null);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
    }

    private async Task<HttpStatusCode> ExchangeAsync(AppLinkCode code)
    {
        var (request, keyPair) = LinkedAppProbe.Request(code);
        keyPair.Dispose();
        using var response = await _linked.PostAsJsonAsync(AppLinkRoutes.Exchange, request);
        return response.StatusCode;
    }

    private async Task<HttpStatusCode> FetchStatusAsync(string? token)
    {
        using var response = await _linked.SendAsync(LinkedAppProbe.FetchRequest(token, LinkedAppProbe.NewRequestNumber()));
        return response.StatusCode;
    }

    private Task<JsonElement> ListAsync() => _owner.GetFromJsonAsync<JsonElement>(AppLinkRoutes.Clients);

    private async Task<AppLinkClient> StoredAsync()
    {
        using var scope = _app.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppLinkSourceTestDbContext>().Set<AppLinkClient>().AsNoTracking().SingleAsync();
    }
}
