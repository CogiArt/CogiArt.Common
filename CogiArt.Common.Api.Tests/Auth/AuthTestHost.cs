// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// A web host with the Auth area on over the test database (<see cref="AuthOnlyTestDbContext"/>), local mode, speech off, the
/// counting hasher and an optional clock. A first middleware sets the client address from <see cref="AddressHeader"/> (<see cref="NoAddress"/> leaves it unknown; without the header an address a startup filter set stays). Requests go
/// through <see cref="SendAsync"/> (with <c>serverMode</c> the hosting start check and the hosting pipeline are removed, so the Auth
/// rules of the server mode run on the test server, and unless
/// <c>serverKeyRing</c> is off the key ring is a fresh one the server mode accepts, for the commands;
/// <c>serverOriginRule</c> puts the pipeline's Origin rule back in front), which adds <c>Sec-Fetch-Site: same-origin</c> (the local Origin rule) and the given cookie.
/// </summary>
internal sealed class AuthTestHost : IAsyncDisposable
{
    internal const string AddressHeader = "X-Test-Client-Address";
    internal const string DefaultAddress = "203.0.113.10";
    internal const string NoAddress = "none";
    internal const string Password = "correct horse battery";
    internal const string CookieName = "owner_session";

    private readonly string? _keyRingFolder;

    private AuthTestHost(WebApplication app, CountingPasswordHasher hasher, string? keyRingFolder)
    {
        _keyRingFolder = keyRingFolder;
        App = app;
        Hasher = hasher;
        Client = app.GetTestClient();
    }

    internal WebApplication App { get; }

    internal CountingPasswordHasher Hasher { get; }

    internal HttpClient Client { get; }

    internal static Task<AuthTestHost> StartAsync(Action<KcAuthOptions>? configure = null, TimeProvider? time = null, LogCapture? logs = null) =>
        StartAsync<AuthOnlyTestDbContext>(configure, time, logs);

    internal static async Task<AuthTestHost> StartAsync<TContext>(
        Action<KcAuthOptions>? configure = null, TimeProvider? time = null, LogCapture? logs = null, Action<CogiArtCommonOptions>? common = null,
        Action<WebApplication>? map = null, Action<IServiceCollection>? services = null, bool serverMode = false, bool serverKeyRing = true,
        bool serverOriginRule = false)
        where TContext : DbContext
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        if (logs is not null)
        {
            builder.Logging.AddProvider(new CapturingLoggerProvider(logs));
        }

        builder.Services.AddDbContext<TContext>(options => options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        if (time is not null)
        {
            builder.Services.AddSingleton(time);
        }

        var hasher = new CountingPasswordHasher();
        builder.Services.AddSingleton<IOwnerPasswordHasher>(hasher);
        builder.Services.AddAuthorization();
        var dataProtection = builder.Services.AddDataProtection();
        services?.Invoke(builder.Services);
        builder.Services.AddCogiArtCommon<TContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Auth.Enabled = true;
            KcAuthOptionsTests.Valid(options.Auth);
            configure?.Invoke(options.Auth);
            common?.Invoke(options);
        });
        string? keyRingFolder = null;
        if (serverMode && serverKeyRing)
        {
            keyRingFolder = Path.Combine(Path.GetTempPath(), "kc-auth-host-" + Guid.NewGuid().ToString("N"));
            var ring = Path.Combine(keyRingFolder, "ring");
            var certificate = TestKeyRingCertificate.Load(TestKeyRingCertificate.Write(Path.Combine(keyRingFolder, "certificate")));
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(ring)).ProtectKeysWithCertificate(certificate);
            builder.Services.PostConfigure<CogiArtCommonOptions>(options => options.Hosting.KeyRingPath = ring);
        }

        if (serverMode)
        {
            builder.Services.RemoveAll<Microsoft.AspNetCore.Hosting.IStartupFilter>();
            var check = builder.Services.Single(descriptor => descriptor.ImplementationType == typeof(KcHostingStartCheckService));
            builder.Services.Remove(check);
        }
        var app = builder.Build();
        if (serverOriginRule)
        {
            app.UseMiddleware<KcOriginRuleMiddleware>();
        }

        app.Use((context, next) =>
        {
            var address = context.Request.Headers[AddressHeader].ToString();
            if (address.Length > 0 || context.Connection.RemoteIpAddress is null)
            {
                context.Connection.RemoteIpAddress = address == NoAddress ? null : IPAddress.Parse(address.Length > 0 ? address : DefaultAddress);
            }

            return next(context);
        });
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapCogiArtCommonAuth();
        map?.Invoke(app);
        await app.StartAsync();
        return new AuthTestHost(app, hasher, keyRingFolder);
    }

    internal Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body = null, string? cookie = null, string? address = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("Sec-Fetch-Site", "same-origin");
        if (cookie is not null)
        {
            request.Headers.Add(HeaderNames.Cookie, cookie);
        }

        if (address is not null)
        {
            request.Headers.Add(AddressHeader, address);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return Client.SendAsync(request);
    }

    internal Task<HttpResponseMessage> PostAsync(string path, object? body = null, string? cookie = null, string? address = null) =>
        SendAsync(HttpMethod.Post, path, body, cookie, address);

    internal Task<HttpResponseMessage> GetAsync(string path, string? cookie = null) => SendAsync(HttpMethod.Get, path, cookie: cookie);

    /// <summary>Sets the owner up and returns the session cookie (<c>name=value</c>).</summary>
    internal async Task<string> SetUpOwnerAsync()
    {
        var response = await PostAsync("/api/session/setup", new { password = Password });
        response.StatusCode.ShouldBeOneOf(HttpStatusCode.NoContent, HttpStatusCode.OK);
        return SessionCookie(response);
    }

    internal async Task<string> SignInAsync(string? address = null)
    {
        var response = await PostAsync("/api/session/login", new { password = Password }, address: address);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return SessionCookie(response);
    }

    internal static string SessionCookie(HttpResponseMessage response) =>
        response.Headers.GetValues(HeaderNames.SetCookie).Select(value => value.Split(';')[0]).Single(value => value.Contains("session=") && !value.EndsWith('='));

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await App.DisposeAsync();
        if (_keyRingFolder is not null && Directory.Exists(_keyRingFolder))
        {
            Directory.Delete(_keyRingFolder, recursive: true);
        }
    }
}