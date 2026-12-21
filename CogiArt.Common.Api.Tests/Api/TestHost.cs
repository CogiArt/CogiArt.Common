// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Preferences;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Tests.Api;

/// <summary>
/// A minimal app host over the test database that maps the preferences, the speech area and the LLM area like an including app (enums
/// as strings through <c>ConfigureHttpJsonOptions</c>), records the endpoint kinds the library hands to its configure callbacks and
/// captures every log line. The named LLM clients never reach the network: <see cref="Llm"/> answers every request (by default like
/// an unreachable host). Data Protection is an ephemeral provider (no key ring is written) and the secret purpose is <see cref="TestSecretPurpose"/>.
/// The speech service address is <see cref="TestSpeechServiceUrl"/> (a closed port) unless the test configures another. The background
/// installation of the speech models is left out unless the test puts it back (<c>WithModelInstaller</c> in its overrides).
/// </summary>
internal sealed class TestHost : IAsyncDisposable
{
    internal const string TestSpeechServiceUrl = "http://127.0.0.1:9/";

    internal const string TestSecretPurpose = "CogiArt.Common.Tests.Secrets.v1";

    private const string SpeechRoutePrefix = "api/speech/";

    private const string LlmRoutePrefix = "api/llm/";

    private readonly WebApplication _app;

    private TestHost(
        WebApplication app, List<KcEndpointKind> kinds, List<KcEndpointKind> speechKinds, List<KcEndpointKind> llmKinds, LogCapture logs)
    {
        _app = app;
        Kinds = kinds;
        SpeechKinds = speechKinds;
        LlmKinds = llmKinds;
        Logs = logs;
        Client = app.GetTestClient();
    }

    internal HttpClient Client { get; }

    internal IReadOnlyList<KcEndpointKind> Kinds { get; }

    internal IReadOnlyList<KcEndpointKind> SpeechKinds { get; }

    internal IReadOnlyList<KcEndpointKind> LlmKinds { get; }

    internal ScriptedLlmHttpClientCustomizer Llm => (ScriptedLlmHttpClientCustomizer)_app.Services.GetRequiredService<ILlmHttpClientCustomizer>();

    internal LogCapture Logs { get; }

    internal IServiceProvider Services => _app.Services;

    /// <summary>Every mapped speech endpoint with its route, its HTTP methods and the kind the library reported for it, in mapping order.</summary>
    internal IReadOnlyList<(string Route, string Method, KcEndpointKind Kind)> SpeechKindsByRoute => KindsByRoute(SpeechRoutePrefix);

    /// <summary>Every mapped LLM endpoint with its route, its HTTP methods and the kind the library reported for it, in mapping order.</summary>
    internal IReadOnlyList<(string Route, string Method, KcEndpointKind Kind)> LlmKindsByRoute => KindsByRoute(LlmRoutePrefix);

    private IReadOnlyList<(string Route, string Method, KcEndpointKind Kind)> KindsByRoute(string prefix) =>
        _app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.OfType<KcEndpointKind>().Any()
                && (endpoint.RoutePattern.RawText ?? string.Empty).StartsWith(prefix, StringComparison.Ordinal))
            .Select(endpoint => (
                endpoint.RoutePattern.RawText ?? string.Empty,
                string.Join(',', endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? []),
                endpoint.Metadata.OfType<KcEndpointKind>().Last()))
            .ToList();

    internal static Task<TestHost> StartAsync(IReadOnlyList<string> supportedLanguages) => StartAsync(supportedLanguages, null, null, null, null);

    internal static Task<TestHost> StartSpeechAsync(Action<KcSpeechOptions>? speech = null, Action<IServiceCollection>? overrides = null) =>
        StartAsync(UiLanguages.All, speech, null, overrides, null);

    internal static Task<TestHost> StartLlmAsync(
        Action<KcLlmOptions>? llm = null,
        Action<IServiceCollection>? overrides = null,
        Action<RouteHandlerBuilder, KcEndpointKind>? endpoint = null) =>
        StartAsync(UiLanguages.All, null, llm, overrides, endpoint);

    internal static WebApplication Build(
        IReadOnlyList<string> supportedLanguages,
        Action<KcSpeechOptions>? speech,
        Action<IServiceCollection>? overrides,
        LogCapture logs,
        Action<KcLlmOptions>? llm = null,
        Action<IServiceCollection>? appPorts = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Logging.SetMinimumLevel(LogLevel.Information);
        builder.Logging.AddProvider(new CapturingLoggerProvider(logs));
        builder.Services.AddDbContext<TestDbContext>(options =>
            options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        builder.Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        appPorts?.Invoke(builder.Services);
        builder.Services.AddCogiArtCommon<TestDbContext>(options =>
        {
            options.SupportedUiLanguages = supportedLanguages;
            options.Speech.LocalSttUrl = TestSpeechServiceUrl;
            options.Llm.Enabled = true;
            options.Llm.SecretPurpose = TestSecretPurpose;
            speech?.Invoke(options.Speech);
            llm?.Invoke(options.Llm);
        });
        builder.Services.AddProblemDetails();
        builder.Services.RemoveAll<ILlmHttpClientCustomizer>();
        builder.Services.AddSingleton<ILlmHttpClientCustomizer, ScriptedLlmHttpClientCustomizer>();
        builder.Services.WithoutModelInstaller();
        overrides?.Invoke(builder.Services);
        return builder.Build();
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }

    private static async Task<TestHost> StartAsync(
        IReadOnlyList<string> supportedLanguages,
        Action<KcSpeechOptions>? speech,
        Action<KcLlmOptions>? llm,
        Action<IServiceCollection>? overrides,
        Action<RouteHandlerBuilder, KcEndpointKind>? llmEndpoint)
    {
        var logs = new LogCapture();
        var app = Build(supportedLanguages, speech, overrides, logs, llm);
        var kinds = new List<KcEndpointKind>();
        var speechKinds = new List<KcEndpointKind>();
        app.MapCogiArtCommonPreferences((_, kind) => kinds.Add(kind));
        app.MapCogiArtCommonSpeech((endpoint, kind) =>
        {
            speechKinds.Add(kind);
            endpoint.WithMetadata(kind);
        });
        var llmKinds = new List<KcEndpointKind>();
        app.MapCogiArtCommonLlm((endpoint, kind) =>
        {
            llmKinds.Add(kind);
            endpoint.WithMetadata(kind);
            llmEndpoint?.Invoke(endpoint, kind);
        });
        await app.StartAsync();
        return new TestHost(app, kinds, speechKinds, llmKinds, logs);
    }
}
