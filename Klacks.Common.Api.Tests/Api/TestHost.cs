// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Common.Api.Preferences;
using Klacks.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Klacks.Common.Api.Tests.Api;

/// <summary>
/// A minimal app host over the test database that maps the preferences area like an including app and records the endpoint kinds the
/// library hands to its configure callback.
/// </summary>
internal sealed class TestHost : IAsyncDisposable
{
    private readonly WebApplication _app;

    private TestHost(WebApplication app, List<KcEndpointKind> kinds)
    {
        _app = app;
        Kinds = kinds;
        Client = app.GetTestClient();
    }

    internal HttpClient Client { get; }

    internal IReadOnlyList<KcEndpointKind> Kinds { get; }

    internal static async Task<TestHost> StartAsync(IReadOnlyList<string> supportedLanguages)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddDbContext<TestDbContext>(options =>
            options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        builder.Services.AddKlacksCommon<TestDbContext>(options => options.SupportedUiLanguages = supportedLanguages);
        builder.Services.AddProblemDetails();

        var app = builder.Build();
        var kinds = new List<KcEndpointKind>();
        app.MapKlacksCommonPreferences((_, kind) => kinds.Add(kind));
        await app.StartAsync();
        return new TestHost(app, kinds);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }
}
