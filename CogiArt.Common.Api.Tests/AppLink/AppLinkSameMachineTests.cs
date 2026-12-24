// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.SameMachine;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>A source and a linked app on one computer: a model service of that computer is taken over only after the proof.</summary>
[TestFixture]
[NonParallelizable]
public class AppLinkSameMachineTests
{
    private const string Cloud = "openai";
    private const string Local = "ollama";
    private const string LocalModel = "llama";
    private const string LocalAddress = "http://127.0.0.1:11434/v1/";
    private const string ForwardedHeader = "X-Forwarded-For";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly FakeSharedProviders _providers = new();
    private readonly LogCapture _logs = new();
    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
    private DirectoryInfo _shared = null!;
    private DirectoryInfo _elsewhere = null!;
    private WebApplication _source = null!;
    private WebApplication _app = null!;
    private SwitchableSourceHandler _wire = null!;
    private HttpClient _linked = null!;
    private HttpClient _sourceOwner = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _shared = Directory.CreateTempSubdirectory("kc-same-machine");
        _elsewhere = Directory.CreateTempSubdirectory("kc-same-machine-other");
        _providers.Providers.Clear();
        _providers.Providers.Add(FakeSharedProviders.Provider(Cloud, "sk-test-cloud-012345", models: FakeSharedProviders.Model("gpt")));
        _providers.Providers.Add(FakeSharedProviders.Provider(
            Local, null, LocalAddress, requiresApiKey: false, models: FakeSharedProviders.Model(LocalModel)));
        _providers.DefaultModelId = LocalModel;
        await StartAsync(sourceReads: _shared.FullName);
    }

    [TearDown]
    public async Task TearDown()
    {
        await StopAsync();
        _shared.Delete(recursive: true);
        _elsewhere.Delete(recursive: true);
    }

    [Test]
    public async Task On_one_computer_the_local_provider_is_taken_over_and_stays()
    {
        await ConnectAndApplyAsync();
        await RefreshAsync();

        var local = await ProviderAsync(Local);
        local.IsShared.ShouldBeTrue();
        local.IsEnabled.ShouldBeTrue();
        local.BaseUrl.ShouldBe(LocalAddress);
        (await ModelAsync(LocalModel)).IsDefault.ShouldBeTrue();
        Directory.GetFiles(Path.Combine(_shared.FullName)).ShouldBeEmpty();
    }

    [Test]
    public async Task A_source_that_cannot_read_the_file_does_not_send_the_local_provider()
    {
        await StopAsync();
        await TestDatabase.ResetAsync();
        await StartAsync(sourceReads: _elsewhere.FullName);
        await ConnectAsync();

        var preview = await PreviewAsync();

        preview.Notes.OnlyAtSource.ShouldContain(Local + " name");
        preview.Notes.Providers.ShouldHaveSingleItem().ProviderId.ShouldBe(Cloud);
    }

    [Test]
    public async Task A_request_through_a_proxy_is_not_answered_with_a_proof()
    {
        await ConnectAsync();
        _wire.Before = request =>
        {
            request.Headers.TryAddWithoutValidation(ForwardedHeader, "192.0.2.7");
            return Task.CompletedTask;
        };

        (await PreviewAsync()).Notes.OnlyAtSource.ShouldContain(Local + " name");
    }

    [Test]
    public async Task An_older_source_ignores_the_question_and_keeps_the_local_provider()
    {
        await ConnectAsync();
        _wire.Before = request =>
        {
            request.Headers.Remove(AppLinkRoutes.SameMachineHeader);
            return Task.CompletedTask;
        };

        (await PreviewAsync()).Notes.OnlyAtSource.ShouldContain(Local + " name");
    }

    [Test]
    public async Task A_proof_that_goes_and_comes_back_switches_the_provider_off_and_on_without_a_question()
    {
        await ConnectAndApplyAsync();
        _wire.Before = request =>
        {
            request.Headers.Remove(AppLinkRoutes.SameMachineHeader);
            return Task.CompletedTask;
        };

        var without = await RefreshAsync();

        (await ProviderAsync(Local)).IsEnabled.ShouldBeFalse();
        without.GetProperty("notes").GetProperty("onlyAtSource").EnumerateArray()
            .Select(name => name.GetString()).ShouldContain(Local + " name");
        _wire.Before = null;

        var with = await RefreshAsync();

        (await ProviderAsync(Local)).IsEnabled.ShouldBeTrue();
        var model = await ModelAsync(LocalModel);
        model.IsEnabled.ShouldBeTrue();
        model.IsDefault.ShouldBeTrue();
        var resting = with.GetProperty("resting");
        (resting.ValueKind == JsonValueKind.Null || resting.GetArrayLength() == 0).ShouldBeTrue(resting.ToString());
    }

    [Test]
    public async Task A_wrong_proof_takes_nothing_over_and_the_next_right_one_does()
    {
        await ConnectAndApplyAsync();
        var (stored, heldTag) = await StoredLinkAsync();
        _wire.Instead = request => SealedAnswer(request, stored, new AppLinkSectionAnswer
        {
            State = AppLinkAnswerStates.Content,
            ContentTag = heldTag,
            SameMachineProof = new string('0', 64),
            Content = AppLinkTravelRule.Select(
                new SharedAiProviderSet { Providers = _providers.Providers, DefaultModelId = LocalModel },
                allowKeyOverPlainHttp: false, includeThisMachine: true),
        });

        await RefreshAsync();

        (await ProviderAsync(Local)).IsEnabled.ShouldBeFalse();
        _wire.Instead = null;

        await RefreshAsync();

        (await ProviderAsync(Local)).IsEnabled.ShouldBeTrue();
    }

    private async Task<((Guid LinkId, byte[] LinkKey) Link, string Tag)> StoredLinkAsync()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var source = await scope.ServiceProvider.GetRequiredService<AppLinkLinkedTestDbContext>()
            .Set<AppLinkSource>().AsNoTracking().SingleAsync();
        return ((source.LinkId, _app.Services.GetRequiredService<AppLinkSecretProtector>().Unprotect(source.ProtectedLinkKey)!),
            source.ContentTag!);
    }

    private static HttpResponseMessage SealedAnswer(
        HttpRequestMessage request, (Guid LinkId, byte[] LinkKey) stored, AppLinkSectionAnswer answer)
    {
        var number = Base64Url.DecodeFromChars(request.Headers.GetValues(AppLinkRoutes.RequestNumberHeader).Single());
        var sealedAnswer = AppLinkCrypto.Seal(
            AppLinkCrypto.SectionKey(stored.LinkKey, number), JsonSerializer.SerializeToUtf8Bytes(answer, AppLinkJson.Options),
            AppLinkCrypto.SectionData(stored.LinkId, AppLinkProtocol.AiProvidersSection, number));
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(AppLinkSealedResponse.From(sealedAnswer), options: AppLinkJson.Options),
        };
    }

    private async Task StartAsync(string sourceReads)
    {
        _source = await AppLinkSourceHost.StartAsync(
            _providers, _logs, _time,
            services: services =>
            {
                services.AddSingleton(new AppLinkSameMachineFolder(sourceReads));
                services.AddSingleton<IStartupFilter, LoopbackConnectionFilter>();
            },
            configure: options => options.AppLink.SourceAddress = "http://127.0.0.1:5999/");
        _app = await AppLinkLinkedHost.StartAsync(
            () => _wire = new SwitchableSourceHandler(_source.GetTestServer().CreateHandler()), _logs, _time,
            services: services => services.AddSingleton(new AppLinkSameMachineFolder(_shared.FullName)));
        _linked = _app.GetTestClient();
        _linked.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
        _sourceOwner = _source.GetTestClient();
        _sourceOwner.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
    }

    private async Task StopAsync()
    {
        _linked.Dispose();
        _sourceOwner.Dispose();
        await _app.DisposeAsync();
        await _source.DisposeAsync();
    }

    private async Task ConnectAsync()
    {
        using var code = await _sourceOwner.PostAsync(AppLinkRoutes.Codes, null);
        var text = (await code.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
        using var response = await _linked.PostAsJsonAsync(AppLinkRoutes.Source, new { code = text });
        response.EnsureSuccessStatusCode();
    }

    private async Task<AppLinkPreview> PreviewAsync() =>
        JsonSerializer.Deserialize<AppLinkPreview>(await _linked.GetStringAsync(AppLinkRoutes.SourcePreview), Json)!;

    private async Task ConnectAndApplyAsync()
    {
        await ConnectAsync();
        var preview = await PreviewAsync();
        using var response = await _linked.PostAsJsonAsync(AppLinkRoutes.SourceApply, new { contentTag = preview.ContentTag });
        response.EnsureSuccessStatusCode();
    }

    private async Task<JsonElement> RefreshAsync()
    {
        _time.Advance(TimeSpan.FromHours(1));
        using var response = await _linked.PostAsync(AppLinkRoutes.SourceRefresh, null);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private async Task<LlmProviderSetting> ProviderAsync(string providerId)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppLinkLinkedTestDbContext>()
            .Set<LlmProviderSetting>().AsNoTracking().SingleAsync(provider => provider.ProviderId == providerId);
    }

    private async Task<LlmModelSetting> ModelAsync(string modelId)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppLinkLinkedTestDbContext>()
            .Set<LlmModelSetting>().AsNoTracking().SingleAsync(model => model.ModelId == modelId);
    }
}
