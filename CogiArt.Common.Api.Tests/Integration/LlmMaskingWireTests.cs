// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Masking;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Usage;
using CogiArt.Common.Api.Tests.Llm.Masking;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// What really leaves over the wire when an app masks: the factory on the test database with the real client of each provider and a
/// recording HTTP handler in place of the network. All values are invented.
/// </summary>
[TestFixture]
public class LlmMaskingWireTests
{
    private const string Mail = "anna.muster@example.net";
    private const string CloudUrl = "https://llm.test/v1/";
    private const string Text = "Anna Müller, " + Mail;

    private static readonly string[] Private = ["Anna", "Müller", "anna.muster", "example.net"];

    private TestDbContext _context = null!;
    private DataProtectionSecretProtector _protector = null!;
    private ServiceProvider _services = null!;
    private List<string> _bodies = null!;
    private string _answer = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
        _protector = LlmFactoryBuilder.Protector();
        _bodies = [];
        _answer = "{}";
        var services = new ServiceCollection();
        services.AddLlmTestServices();
        services.AddHttpClient(LlmHttpClientNames.Llm).ConfigurePrimaryHttpMessageHandler(() => new FuncHttpMessageHandler(AnswerAsync));
        _services = services.BuildServiceProvider();
    }

    [TearDown]
    public async Task TearDown()
    {
        await _context.DisposeAsync();
        await _services.DisposeAsync();
    }

    [TestCase("local-test", """{"choices":[{"message":{"role":"assistant","content":"Hallo XNAME-0001"},"finish_reason":"stop"}]}""")]
    [TestCase("openai", """{"choices":[{"message":{"role":"assistant","content":"Hallo XNAME-0001"},"finish_reason":"stop"}]}""")]
    [TestCase("mistral", """{"choices":[{"message":{"role":"assistant","content":"Hallo XNAME-0001"},"finish_reason":"stop"}]}""")]
    [TestCase("deepseek", """{"choices":[{"message":{"role":"assistant","content":"Hallo XNAME-0001"},"finish_reason":"stop"}]}""")]
    [TestCase("anthropic", """{"content":[{"type":"text","text":"Hallo XNAME-0001"}],"stop_reason":"end_turn"}""")]
    [TestCase("google", """{"candidates":[{"content":{"role":"model","parts":[{"text":"Hallo XNAME-0001"}]},"finishReason":"STOP"}]}""")]
    public async Task No_value_leaves_in_any_text_and_the_answer_has_it_again(string providerId, string answer)
    {
        _answer = answer;
        var llm = await ResolveAsync(providerId, CloudUrl, new FixedMaskValues([new(LlmMaskKind.Name, "Anna Müller")]));

        var response = await llm.Provider.ProcessAsync(Request(llm.ApiModelId));

        llm.IsMasked.ShouldBeTrue();
        response.Content.ShouldBe("Hallo Anna Müller");
        var texts = Strings(JsonNode.Parse(_bodies.ShouldHaveSingleItem())).ToList();
        foreach (var value in Private)
        {
            texts.ShouldAllBe(text => !text.Contains(value, StringComparison.OrdinalIgnoreCase));
        }

        string.Concat(texts).Split("XMAIL-0001 ").Length.ShouldBe(6);
    }

    [Test]
    public async Task A_local_model_gets_the_text_as_it_is()
    {
        var llm = await ResolveAsync("local-test", "http://ollama:11434/v1/", new FixedMaskValues(null));

        await llm.Provider.ProcessAsync(Request(llm.ApiModelId));

        llm.IsMasked.ShouldBeFalse();
        Strings(JsonNode.Parse(_bodies.ShouldHaveSingleItem())).ShouldContain(text => text.Contains(Mail, StringComparison.Ordinal));
    }

    [Test]
    public async Task Without_a_value_source_the_client_stays_as_it_was()
    {
        var llm = await ResolveAsync("local-test", CloudUrl, null);

        llm.IsMasked.ShouldBeFalse();
        llm.Provider.ShouldBeOfType<GenericOpenAiCompatibleLlmProviderClient>();
    }

    [Test]
    public async Task Without_known_values_nothing_leaves()
    {
        var llm = await ResolveAsync("local-test", CloudUrl, new FixedMaskValues(null));

        (await llm.Provider.ProcessAsync(Request(llm.ApiModelId))).Success.ShouldBeFalse();
        Should.Throw<NotSupportedException>(() => llm.Provider.ProcessStreamAsync(Request(llm.ApiModelId)));
        _bodies.ShouldBeEmpty();
    }

    [Test]
    public async Task A_counted_and_masked_model_still_hands_its_address_on()
    {
        var recorder = new RecordingCallRecorder();
        var llm = await ResolveAsync("local-test", CloudUrl, new FixedMaskValues(), recorder);

        llm.LocalCandidateBaseUrl.ShouldBe(CloudUrl);
        llm.Provider.ShouldBeOfType<MaskingLlmProvider>();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task The_switch_of_the_app_reaches_the_resolved_model(bool masking)
    {
        await AddModelAsync("local-test", CloudUrl);
        var services = new ServiceCollection().AddLogging().AddSingleton<ISecretProtector>(_protector).AddScoped(_ => TestDatabase.CreateContext());
        services.AddCogiArtCommon<TestDbContext>(options =>
        {
            options.Llm.Enabled = true;
            options.Llm.SecretPurpose = LlmFactoryBuilder.SecretPurpose;
        });
        if (masking)
        {
            services.AddCogiArtCommonLlmMasking<FixedMaskValues>();
        }

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var llm = await scope.ServiceProvider.GetRequiredService<ILlmProviderFactory>().ResolveDefaultAsync(CancellationToken.None);

        llm.ShouldNotBeNull().IsMasked.ShouldBe(masking);
    }

    [Test]
    public async Task The_values_of_the_house_reach_the_resolved_model()
    {
        await AddModelAsync("local-test", CloudUrl);
        var services = new ServiceCollection().AddLogging().AddSingleton<ISecretProtector>(_protector).AddScoped(_ => TestDatabase.CreateContext());
        services.AddCogiArtCommon<TestDbContext>(options =>
        {
            options.Llm.Enabled = true;
            options.Llm.SecretPurpose = LlmFactoryBuilder.SecretPurpose;
        });
        services.AddCogiArtCommonLlmMasking<FixedMaskValues>().AddSingleton<IHouseMaskValues>(new FixedHouseMaskValues(null));
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var llm = (await scope.ServiceProvider.GetRequiredService<ILlmProviderFactory>().ResolveDefaultAsync(CancellationToken.None)).ShouldNotBeNull();

        (await llm.Provider.ProcessAsync(Request("test-model"))).Error.ShouldBe(LlmMaskDefaults.ValuesUnknownError);
    }

    [Test]
    public void The_registration_keeps_one_source_for_the_whole_app()
    {
        var descriptor = new ServiceCollection().AddCogiArtCommonLlmMasking<FixedMaskValues>().ShouldHaveSingleItem();

        descriptor.ServiceType.ShouldBe(typeof(ILlmMaskValueSource));
        descriptor.Lifetime.ShouldBe(ServiceLifetime.Singleton);
    }

    private static LLMProviderRequest Request(string modelId) => new()
    {
        ModelId = modelId,
        SystemPrompt = Text + " ",
        VolatileSystemPrompt = Text + " ",
        ConversationHistory = [new LLMMessage { Role = "user", Content = Text + " " }, new LLMMessage { Role = "assistant", Content = "ok" }],
        Message = Text + " ",
        AvailableFunctions = [new LLMFunction { Name = "send", Description = Text + " " }],
    };

    private async Task<HttpResponseMessage> AnswerAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        _bodies.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
        return new HttpResponseMessage { Content = new StringContent(_answer, System.Text.Encoding.UTF8, "application/json") };
    }

    private async Task<ConfiguredLlm> ResolveAsync(
        string providerId, string baseUrl, ILlmMaskValueSource? source, ILlmCallRecorder? recorder = null)
    {
        await AddModelAsync(providerId, baseUrl);
        var factory = LlmFactoryBuilder.Factory(
            _services, _context, _protector, NullLogger<LlmProviderFactory>.Instance, recorder: recorder, maskValues: source);
        return (await factory.ResolveDefaultAsync(CancellationToken.None)).ShouldNotBeNull();
    }

    private async Task AddModelAsync(string providerId, string baseUrl)
    {
        _context.Set<LlmProviderSetting>().Add(new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = "Test", BaseUrl = baseUrl,
            ProtectedApiKey = null, RequiresApiKey = false, IsEnabled = true,
        });
        _context.Set<LlmModelSetting>().Add(new LlmModelSetting
        {
            Id = Guid.NewGuid(), ModelId = "m", ProviderId = providerId, ApiModelId = "test-model", ModelName = "Test", IsDefault = true, IsEnabled = true,
        });
        await _context.SaveChangesAsync();
    }

    private static IEnumerable<string> Strings(JsonNode? node) => node switch
    {
        JsonObject value => value.SelectMany(pair => Strings(pair.Value)),
        JsonArray items => items.SelectMany(Strings),
        JsonValue leaf when leaf.TryGetValue<string>(out var text) => [text],
        _ => [],
    };
}
