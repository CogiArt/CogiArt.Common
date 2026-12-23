// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Preferences;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The start check of the Auth area: an owner endpoint of an area the app maps (preferences here) without an authorization requirement
/// stops the start in the server mode and is logged as a warning in the local mode; pinned to the Auth scheme it starts and refuses an
/// anonymous call with 401.
/// </summary>
[TestFixture]
public class OwnerEndpointCheckTests
{
    private AuthTestHost? _host;
    private string? _folder;

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [TearDown]
    public async Task TearDown()
    {
        if (_host is not null)
        {
            await _host.DisposeAsync();
            _host = null;
        }

        if (_folder is not null && Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Test]
    public async Task An_unprotected_owner_endpoint_stops_the_start_in_the_server_mode()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(serverMode: true, pin: false));

        failure.Message.ShouldStartWith(KcAuthOptions.UnprotectedOwnerEndpointsMessage);
        failure.Message.ShouldContain(PreferenceRoutes.Theme);
    }

    [Test]
    public async Task An_unprotected_owner_endpoint_is_a_warning_in_the_local_mode()
    {
        var logs = new LogCapture();

        await StartAsync(serverMode: false, pin: false, logs);

        logs.Messages.ShouldContain(message => message.Contains(KcAuthOptions.UnprotectedOwnerEndpointsMessage) && message.Contains(PreferenceRoutes.Theme));
    }

    [Test]
    public async Task Owner_endpoints_pinned_to_the_auth_scheme_start_and_refuse_an_anonymous_call()
    {
        var logs = new LogCapture();
        await StartAsync(serverMode: true, pin: true, logs);

        logs.Messages.ShouldNotContain(message => message.Contains(KcAuthOptions.UnprotectedOwnerEndpointsMessage));
        (await _host!.GetAsync("/" + PreferenceRoutes.Preferences)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await _host.SendAsync(HttpMethod.Put, "/" + PreferenceRoutes.Theme, new { theme = "dark" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private async Task StartAsync(bool serverMode, bool pin, LogCapture? logs = null)
    {
        _folder = Path.Combine(Path.GetTempPath(), "kc-auth-" + Guid.NewGuid().ToString("N"));
        var file = Path.Combine(_folder, "setup-code.txt");
        _host = await AuthTestHost.StartAsync<AuthOnlyTestDbContext>(
            auth => auth.SetupCodeFile = file,
            logs: logs,
            common: serverMode
                ? options =>
                {
                    options.Hosting.Mode = KcHostingMode.Server;
                    options.Hosting.PublicOrigin = "https://app.example.org";
                }
                : null,
            map: app => app.MapCogiArtCommonPreferences((endpoint, _) =>
            {
                if (pin)
                {
                    endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName);
                }
            }),
            serverMode: serverMode);
    }
}