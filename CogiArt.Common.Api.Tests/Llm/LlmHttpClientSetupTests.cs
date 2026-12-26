// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// The four named clients of the LLM area: without an app customizer each one connects directly (no redirect, no proxy, connections
/// renewed after two minutes, no connect guard; the model client caps its answers), so the library never refuses a private or LAN address; an app's customizer gives the
/// primary handler and extra handlers of every one of them (where the app puts its own destination rules).
/// </summary>
[TestFixture]
public class LlmHttpClientSetupTests
{
    private static readonly string[] Names = [LlmHttpClientNames.Llm, LlmHttpClientNames.Sync, LlmHttpClientNames.Discovery, LlmHttpClientNames.CloudStt];

    [Test]
    public void Without_a_customizer_every_client_connects_directly_without_redirect_proxy_or_guard()
    {
        using var services = new ServiceCollection().AddLogging().AddCogiArtCommonLlmHttpClients().BuildServiceProvider();

        foreach (var name in Names)
        {
            var handler = Build(services, name).PrimaryHandler.ShouldBeOfType<SocketsHttpHandler>(name);
            handler.AllowAutoRedirect.ShouldBeFalse(name);
            handler.UseProxy.ShouldBeFalse(name);
            handler.UseCookies.ShouldBeFalse(name);
            handler.PooledConnectionLifetime.ShouldBe(TimeSpan.FromMinutes(2), name);
            handler.ConnectCallback.ShouldBeNull(name);
        }

        Build(services, LlmHttpClientNames.Sync).AdditionalHandlers.ShouldHaveSingleItem().ShouldBeOfType<ResponseObservingHandler>();
        Build(services, LlmHttpClientNames.Llm).AdditionalHandlers.ShouldHaveSingleItem().ShouldBeOfType<ResponseSizeCapHandler>();
    }

    [Test]
    public void The_customizer_primary_handler_is_used_for_every_llm_client()
    {
        var customizer = new RecordingCustomizer();
        using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<ILlmHttpClientCustomizer>(customizer)
            .AddCogiArtCommonLlmHttpClients()
            .BuildServiceProvider();

        foreach (var name in Names)
        {
            var builder = Build(services, name);
            builder.PrimaryHandler.ShouldBeSameAs(customizer.Primary);
            builder.AdditionalHandlers.OfType<MarkerHandler>().ShouldHaveSingleItem();
        }

        customizer.PrimaryNames.ShouldBe(Names, ignoreOrder: true);
        customizer.HandlerNames.ShouldBe(Names, ignoreOrder: true);
        Build(services, LlmHttpClientNames.Sync).AdditionalHandlers[0].ShouldBeOfType<ResponseObservingHandler>();
        Build(services, LlmHttpClientNames.Llm).AdditionalHandlers[0].ShouldBeOfType<ResponseSizeCapHandler>();
    }

    [Test]
    public void The_clients_carry_their_time_and_size_limits()
    {
        using var services = new ServiceCollection().AddLogging().AddCogiArtCommonLlmHttpClients().BuildServiceProvider();
        var factory = services.GetRequiredService<IHttpClientFactory>();

        factory.CreateClient(LlmHttpClientNames.Llm).Timeout.ShouldBe(TimeSpan.FromMinutes(5));
        factory.CreateClient(LlmHttpClientNames.Llm).MaxResponseContentBufferSize.ShouldBe(2 * 1024 * 1024);
        factory.CreateClient(LlmHttpClientNames.Sync).Timeout.ShouldBe(TimeSpan.FromSeconds(30));
        factory.CreateClient(LlmHttpClientNames.Sync).MaxResponseContentBufferSize.ShouldBe(4 * 1024 * 1024);
        factory.CreateClient(LlmHttpClientNames.Discovery).Timeout.ShouldBe(TimeSpan.FromSeconds(5));
        factory.CreateClient(LlmHttpClientNames.Discovery).MaxResponseContentBufferSize.ShouldBe(64 * 1024);
        factory.CreateClient(LlmHttpClientNames.CloudStt).Timeout.ShouldBe(Timeout.InfiniteTimeSpan);
    }

    [Test]
    public async Task Without_a_customizer_a_lan_address_is_called()
    {
        var handler = new FuncHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"choices":[{"index":0,"message":{"role":"assistant","content":"ok"},"finish_reason":"stop"}]}"""),
        }));
        var client = new GenericOpenAiCompatibleLlmProviderClient(
            new HttpClient(handler), NullLogger<GenericOpenAiCompatibleLlmProviderClient>.Instance, Options.Create(new Core.CogiArtCommonOptions()));
        client.Configure(new LLMProvider
        {
            ProviderId = "ollama", ProviderName = "Ollama", BaseUrl = "http://192.168.1.20:11434/v1/", IsEnabled = true, RequiresApiKey = false,
        });

        var response = await client.ProcessAsync(new LLMProviderRequest { Message = "hi", ModelId = "llama3" });

        response.Success.ShouldBeTrue();
        handler.Requests.ShouldHaveSingleItem().RequestUri!.ToString().ShouldStartWith("http://192.168.1.20:11434/v1/");
    }

    [Test]
    public async Task No_provider_is_told_the_name_of_another_program()
    {
        var handler = new FuncHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"choices":[{"index":0,"message":{"role":"assistant","content":"ok"},"finish_reason":"stop"}]}"""),
        }));
        var client = new GenericOpenAiCompatibleLlmProviderClient(
            new HttpClient(handler), NullLogger<GenericOpenAiCompatibleLlmProviderClient>.Instance, Options.Create(new Core.CogiArtCommonOptions()));
        client.Configure(new LLMProvider
        {
            ProviderId = "kimi", ProviderName = "Kimi", BaseUrl = "https://api.kimi.com/coding/v1/", ApiKey = "test-key", IsEnabled = true,
        });

        await client.ProcessAsync(new LLMProviderRequest { Message = "hi", ModelId = "kimi-for-coding" });

        handler.Requests.ShouldHaveSingleItem().Headers.UserAgent.ShouldBeEmpty();
    }

    [Test]
    public void The_default_customizer_refuses_no_destination() =>
        new NoLlmHttpClientCustomizer().IsRefusedDestination(new HttpRequestException("refused")).ShouldBeFalse();

    private static HttpMessageHandlerBuilder Build(IServiceProvider services, string name)
    {
        var options = services.GetRequiredService<IOptionsMonitor<HttpClientFactoryOptions>>().Get(name);
        var builder = services.GetRequiredService<HttpMessageHandlerBuilder>();
        builder.Name = name;
        foreach (var action in options.HttpMessageHandlerBuilderActions)
        {
            action(builder);
        }

        return builder;
    }

    private sealed class RecordingCustomizer : ILlmHttpClientCustomizer
    {
        internal HttpMessageHandler Primary { get; } = new FuncHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage()));

        internal List<string> PrimaryNames { get; } = [];

        internal List<string> HandlerNames { get; } = [];

        public HttpMessageHandler? CreatePrimaryHandler(string clientName, IServiceProvider services)
        {
            PrimaryNames.Add(clientName);
            return Primary;
        }

        public IReadOnlyList<DelegatingHandler> CreateHandlers(string clientName, IServiceProvider services)
        {
            HandlerNames.Add(clientName);
            return [new MarkerHandler()];
        }

        public bool IsRefusedDestination(Exception exception) => false;
    }

    private sealed class MarkerHandler : DelegatingHandler;
}