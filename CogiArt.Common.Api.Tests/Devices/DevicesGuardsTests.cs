// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Devices.Auth;
using CogiArt.Common.Api.Devices.Guards;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Devices;

/// <summary>
/// The Devices endpoint guard an app runs in its own tests: clean for proper device routes; it names a device route whose scope the app
/// did not declare, a device route that also carries the owner's rules (owner marker, fresh sign-in, the owner scheme) and a route outside
/// the device routes that accepts the device scheme.
/// </summary>
[TestFixture]
public class DevicesGuardsTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private AuthTestHost? _host;

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [TearDown]
    public async Task TearDown()
    {
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }
    }

    [Test]
    public async Task Proper_device_routes_are_clean() =>
        (await ViolationsAsync(_ => { })).ShouldBeEmpty();

    [Test]
    public async Task A_device_route_with_an_undeclared_scope_is_named() =>
        (await ViolationsAsync(app => app.MapGet("/api/test/other", () => Results.Ok()).RequireDevice("other")))
            .ShouldHaveSingleItem().ShouldContain("/api/test/other");

    [Test]
    public async Task A_device_route_with_the_fresh_sign_in_is_named() =>
        (await ViolationsAsync(app => app.MapGet("/api/test/fresh", () => Results.Ok()).RequireDevice("fetch").RequireFreshOwnerSignIn()))
            .ShouldHaveSingleItem().ShouldContain("/api/test/fresh");

    [Test]
    public async Task A_device_route_with_the_owner_marker_or_scheme_is_named()
    {
        var violations = await ViolationsAsync(app =>
        {
            app.MapGet("/api/test/marked", () => Results.Ok()).RequireDevice("fetch").WithMetadata(KcOwnerEndpointMetadata.Instance);
            app.MapGet("/api/test/both", () => Results.Ok()).RequireDevice("fetch").RequireScheme(KcAuthOptions.DefaultSchemeName);
        });

        violations.Count.ShouldBe(2);
        violations.ShouldContain(line => line.Contains("/api/test/marked"));
        violations.ShouldContain(line => line.Contains("/api/test/both"));
    }

    [Test]
    public async Task A_route_outside_the_device_routes_with_the_device_scheme_is_named() =>
        (await ViolationsAsync(app => app.MapGet("/api/test/foreign", () => Results.Ok())
                .RequireAuthorization(new AuthorizationPolicyBuilder(KcDevicesAuthentication.SchemeName).RequireAuthenticatedUser().Build())))
            .ShouldHaveSingleItem().ShouldContain("/api/test/foreign");

    private async Task<IReadOnlyList<string>> ViolationsAsync(Action<WebApplication> map)
    {
        _host = await DevicesTestHost.StartAsync(new ManualTimeProvider(Start), map: map);
        return DevicesGuards.EndpointViolations(_host.App.Services, KcAuthOptions.DefaultSchemeName);
    }
}
