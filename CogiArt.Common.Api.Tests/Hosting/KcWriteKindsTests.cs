// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>The kinds of writing routes over a real pipeline, for minimal routes and controllers, and the list for the guard test of an app.</summary>
[TestFixture]
public class KcWriteKindsTests
{
    private const string Own = "http://localhost";
    private const string Frame = "http://localhost:5600";

    private WebApplication? _app;

    [TearDown]
    public async Task TearDown()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
            _app = null;
        }
    }

    [TestCase("ordinary", Frame, true)]
    [TestCase("ordinary", Own, true)]
    [TestCase("ordinary", null, true)]
    [TestCase("controller/ordinary", Frame, true)]
    [TestCase("own-page", Frame, false)]
    [TestCase("own-page", null, false)]
    [TestCase("own-page", Own, true)]
    [TestCase("controller/own-page", Frame, false)]
    [TestCase("controller/own-page", null, false)]
    [TestCase("controller/own-page", Own, true)]
    [TestCase("program", Frame, false)]
    [TestCase("program", null, true)]
    [TestCase("none", Frame, false)]
    [TestCase("none", Own, true)]
    [TestCase("none", null, true)]
    [TestCase("group/inner", Frame, true)]
    [TestCase("group/closed", Frame, false)]
    [TestCase("group/house", Frame, false)]
    [TestCase("group/house", Own, true)]
    public async Task A_write_passes_as_the_kind_of_its_route_says(string route, string? origin, bool passes)
    {
        await StartAsync([Frame]);

        var answer = await SendAsync(HttpMethod.Post, "/api/test/" + route, origin);

        answer.StatusCode.ShouldBe(passes ? HttpStatusCode.NoContent : HttpStatusCode.Forbidden);
        answer.Headers.Contains(KcFreshSignIn.HeaderName).ShouldBe(!passes);
        if (!passes)
        {
            answer.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.OwnPageValue]);
        }
    }

    [TestCase(Frame)]
    [TestCase(null)]
    public async Task Reading_a_route_of_the_own_page_is_refused_without_the_origin_of_the_own_page(string? origin)
    {
        await StartAsync([Frame]);

        (await SendAsync(HttpMethod.Get, "/api/test/secret", origin)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Reading_needs_no_kind()
    {
        await StartAsync([Frame]);

        (await SendAsync(HttpMethod.Get, "/api/test/read", Frame)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_socket_without_a_kind_is_not_opened_from_the_frame()
    {
        await StartAsync([Frame]);
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/test/read");
        request.Headers.Add("Origin", Frame);
        request.Headers.Add("Upgrade", "websocket");

        (await _app!.GetTestClient().SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestCase("ordinary")]
    [TestCase("own-page")]
    [TestCase("none")]
    [TestCase("controller/own-page")]
    public async Task Without_frame_origins_a_kind_changes_nothing(string route)
    {
        await StartAsync([]);

        (await SendAsync(HttpMethod.Post, "/api/test/" + route, null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Post, "/api/test/" + route, Own)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Get, KcFrameSignal.Path, null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task The_signal_names_the_version_of_the_rules()
    {
        await StartAsync([Frame]);

        var answer = await SendAsync(HttpMethod.Get, KcFrameSignal.Path, null);

        answer.StatusCode.ShouldBe(HttpStatusCode.OK);
        answer.Content.Headers.ContentType!.MediaType.ShouldBe("application/json");
        (await answer.Content.ReadAsStringAsync()).ShouldBe("{\"writeRules\":1}");
    }

    [Test]
    public async Task Exactly_the_writing_routes_without_a_kind_are_listed()
    {
        await StartAsync([]);

        KcWriteKinds.Unclassified(_app!.Services.GetRequiredService<EndpointDataSource>().Endpoints)
            .ShouldBe([" api/test/every-method", "POST api/test/none"], ignoreOrder: true);
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? origin)
    {
        var request = new HttpRequestMessage(method, path);
        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        return _app!.GetTestClient().SendAsync(request);
    }

    private async Task StartAsync(IReadOnlyList<string> frames)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(KcWriteTestController).Assembly);
        builder.Services.AddAuthentication();
        builder.Services.AddAuthorization(options => options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAssertion(
            context => context.Resource is HttpContext http && http.GetEndpoint() is null).Build());
        builder.Services.AddDbContext<ProfileTestDbContext>(options => options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        builder.Services.AddCogiArtCommon<ProfileTestDbContext>(
            options =>
            {
                options.Speech.Enabled = false;
                options.Profile.Enabled = true;
                options.Hosting.FrameOrigins = frames;
            });
        _app = builder.Build();
        _app.MapControllers().AllowAnonymous().WithWriteKind(KcWriteKind.Ordinary);
        var routes = _app.MapGroup("api/test").AllowAnonymous();
        routes.MapPost("ordinary", () => Results.NoContent()).WithWriteKind(KcWriteKind.Ordinary);
        routes.MapPost("own-page", () => Results.NoContent()).RequireOwnPage();
        routes.MapPost("program", () => Results.NoContent()).WithWriteKind(KcWriteKind.Program);
        routes.MapPost("none", () => Results.NoContent());
        routes.MapGet("read", () => Results.NoContent());
        routes.MapGet("secret", () => Results.NoContent()).RequireOwnPage();
        routes.Map("every-method", () => Results.NoContent());
        var group = routes.MapGroup("group").WithWriteKind(KcWriteKind.Ordinary);
        group.MapPost("inner", () => Results.NoContent());
        group.MapPost("closed", () => Results.NoContent()).RequireOwnPage();
        group.MapPost("house", () => Results.NoContent()).RefusedAtHouse();
        await _app.StartAsync();
    }
}
