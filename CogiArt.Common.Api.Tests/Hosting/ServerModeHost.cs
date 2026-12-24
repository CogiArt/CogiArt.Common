// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// A web host in the server mode with everything the start check needs: public origin <see cref="PublicOrigin"/>, a key ring in its own
/// temporary folder protected by a test certificate, the Production environment, speech off, the database port closed (only the model
/// is read). By default it runs on the test server (whose connections have no client address, like the Unix socket) with the socket URL
/// in <c>urls</c> (outside Windows in a folder of its own, which the start check demands), so the socket is the trusted proxy; <c>kestrel</c> runs it on real Kestrel instead. The test maps its routes and may
/// add middleware in front of them; a configuration and hosting changes are applied last. With <c>mcp</c> the MCP area is on over the real test
/// database (one owner, the test owner scheme for the owner routes).
/// </summary>
internal sealed class ServerModeHost : IAsyncDisposable
{
    internal const string PublicOrigin = "https://app.example.org";
    internal const string PublicHost = "app.example.org";
    internal const string SocketUrl = "http://unix:/run/app/api.sock";

    private const string SocketFolderName = "run";
    private const string SocketFileName = "api.sock";

    private readonly string _folder;

    private ServerModeHost(WebApplication app, string folder)
    {
        App = app;
        _folder = folder;
    }

    internal WebApplication App { get; }

    internal static async Task<ServerModeHost> StartAsync(
        Action<WebApplication>? map = null,
        Action<KcHostingOptions>? hosting = null,
        Dictionary<string, string?>? configuration = null,
        bool kestrel = false,
        LogCapture? logs = null,
        Action<IServiceCollection>? services = null,
        Action<IWebHostBuilder>? webHost = null,
        Action<WebApplication>? beforeStart = null,
        bool mcp = false,
        bool keyRingWithoutPrivateKey = false,
        bool speech = false,
        Action<KcMcpOptions>? mcpOptions = null)
    {
        var folder = Path.Combine(Path.GetTempPath(), $"kc-server-host-{Guid.NewGuid():N}");
        var ring = Path.Combine(folder, "keyring");
        var certificate = TestKeyRingCertificate.Load(TestKeyRingCertificate.Write(Path.Combine(folder, "cert"), withPrivateKey: !keyRingWithoutPrivateKey));
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        if (!kestrel)
        {
            builder.WebHost.UseTestServer();
            builder.Configuration["urls"] = OperatingSystem.IsWindows() ? SocketUrl : StandInSocketUrl(folder);
        }

        webHost?.Invoke(builder.WebHost);
        builder.Logging.ClearProviders();
        if (logs is not null)
        {
            builder.Logging.AddProvider(new CapturingLoggerProvider(logs));
        }

        if (configuration is not null)
        {
            builder.Configuration.AddInMemoryCollection(configuration);
        }

        builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(ring)).ProtectKeysWithCertificate(certificate);
        services?.Invoke(builder.Services);
        void Configure(CogiArtCommonOptions options)
        {
            options.Speech.Enabled = speech;
            options.Speech.LocalSttUrl = TestHost.TestSpeechServiceUrl;
            options.Hosting.Mode = KcHostingMode.Server;
            options.Hosting.PublicOrigin = PublicOrigin;
            options.Hosting.KeyRingPath = ring;
            hosting?.Invoke(options.Hosting);
        }

        if (mcp)
        {
            builder.Services.AddDbContext<McpOnlyTestDbContext>(
                options => options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
            builder.Services.AddAuthorization();
            builder.Services.AddAuthentication()
                .AddScheme<AuthenticationSchemeOptions, TestOwnerAuthenticationHandler>(TestOwnerAuthenticationHandler.SchemeName, configureOptions: null);
            builder.Services.AddCogiArtCommon<McpOnlyTestDbContext>(options =>
            {
                Configure(options);
                options.Mcp.Enabled = true;
                options.Mcp.SingleOwner = true;
                KcMcpOptionsTests.Valid(options.Mcp);
                mcpOptions?.Invoke(options.Mcp);
            });
        }
        else if (speech)
        {
            builder.Services.AddDbContext<SpeechOnlyTestDbContext>(
                options => options.UseNpgsql(HostingStartCheckTests.ClosedDatabase).UseSnakeCaseNamingConvention());
            builder.Services.AddCogiArtCommon<SpeechOnlyTestDbContext>(Configure);
        }
        else
        {
            builder.Services.AddDbContext<PreferencesOnlyTestDbContext>(
                options => options.UseNpgsql(HostingStartCheckTests.ClosedDatabase).UseSnakeCaseNamingConvention());
            builder.Services.AddCogiArtCommon<PreferencesOnlyTestDbContext>(Configure);
        }

        var app = builder.Build();
        if (mcp)
        {
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapCogiArtCommonMcp(TestOwnerAuthenticationHandler.SchemeName);
        }

        map?.Invoke(app);
        beforeStart?.Invoke(app);
        try
        {
            await app.StartAsync();
            return new ServerModeHost(app, folder);
        }
        catch
        {
            await app.DisposeAsync();
            DeleteFolder(folder);
            throw;
        }
    }

    internal HttpClient Client() => App.GetTestClient();

    public async ValueTask DisposeAsync()
    {
        await App.DisposeAsync();
        DeleteFolder(_folder);
    }

    /// <summary>The test server creates no socket; an empty file stands where Kestrel would, so that the start check finds it.</summary>
    private static string StandInSocketUrl(string folder)
    {
        var socket = Path.Combine(TestSocketFolder.Create(Path.Combine(folder, SocketFolderName)), SocketFileName);
        File.WriteAllBytes(socket, []);
        return "http://unix:" + socket;
    }

    private static void DeleteFolder(string folder)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
