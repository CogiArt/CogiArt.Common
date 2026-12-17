// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Klacks.Common.Api.Core;
using Klacks.Common.Api.Preferences;
using Klacks.Common.Api.Speech;
using Klacks.Common.Api.Tests.Integration;
using Klacks.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Klacks.Common.Api.Tests.Api;

/// <summary>
/// A minimal app host over the test database that maps the preferences and the speech area like an including app (enums as strings
/// through <c>ConfigureHttpJsonOptions</c>), records the endpoint kinds the library hands to its configure callbacks and captures every
/// log line. Data Protection is an ephemeral provider (no key ring is written) and the secret purpose is <see cref="TestSecretPurpose"/>.
/// The speech service address is <see cref="TestSpeechServiceUrl"/> (a closed port) unless the test configures another.
/// </summary>
internal sealed class TestHost : IAsyncDisposable
{
    internal const string TestSpeechServiceUrl = "http://127.0.0.1:9/";

    internal const string TestSecretPurpose = "Klacks.Common.Tests.Secrets.v1";

    private readonly WebApplication _app;

    private TestHost(WebApplication app, List<KcEndpointKind> kinds, List<KcEndpointKind> speechKinds, LogCapture logs)
    {
        _app = app;
        Kinds = kinds;
        SpeechKinds = speechKinds;
        Logs = logs;
        Client = app.GetTestClient();
    }

    internal HttpClient Client { get; }

    internal IReadOnlyList<KcEndpointKind> Kinds { get; }

    internal IReadOnlyList<KcEndpointKind> SpeechKinds { get; }

    internal LogCapture Logs { get; }

    internal IServiceProvider Services => _app.Services;

    /// <summary>Every mapped endpoint with its route, its HTTP methods and the kind the library reported for it, in mapping order.</summary>
    internal IReadOnlyList<(string Route, string Method, KcEndpointKind Kind)> SpeechKindsByRoute =>
        _app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.OfType<KcEndpointKind>().Any())
            .Select(endpoint => (
                endpoint.RoutePattern.RawText ?? string.Empty,
                string.Join(',', endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? []),
                endpoint.Metadata.OfType<KcEndpointKind>().Last()))
            .ToList();

    internal static Task<TestHost> StartAsync(IReadOnlyList<string> supportedLanguages) => StartAsync(supportedLanguages, null, null);

    internal static Task<TestHost> StartSpeechAsync(Action<KcSpeechOptions>? speech = null, Action<IServiceCollection>? overrides = null) =>
        StartAsync(UiLanguages.All, speech, overrides);

    internal static WebApplication Build(
        IReadOnlyList<string> supportedLanguages, Action<KcSpeechOptions>? speech, Action<IServiceCollection>? overrides, LogCapture logs)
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
        builder.Services.AddKlacksCommon<TestDbContext>(options =>
        {
            options.SupportedUiLanguages = supportedLanguages;
            options.Speech.LocalSttUrl = TestSpeechServiceUrl;
            options.Llm.SecretPurpose = TestSecretPurpose;
            speech?.Invoke(options.Speech);
        });
        builder.Services.AddProblemDetails();
        overrides?.Invoke(builder.Services);
        return builder.Build();
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }

    private static async Task<TestHost> StartAsync(
        IReadOnlyList<string> supportedLanguages, Action<KcSpeechOptions>? speech, Action<IServiceCollection>? overrides)
    {
        var logs = new LogCapture();
        var app = Build(supportedLanguages, speech, overrides, logs);
        var kinds = new List<KcEndpointKind>();
        var speechKinds = new List<KcEndpointKind>();
        app.MapKlacksCommonPreferences((_, kind) => kinds.Add(kind));
        app.MapKlacksCommonSpeech((endpoint, kind) =>
        {
            speechKinds.Add(kind);
            endpoint.WithMetadata(kind);
        });
        await app.StartAsync();
        return new TestHost(app, kinds, speechKinds, logs);
    }
}
