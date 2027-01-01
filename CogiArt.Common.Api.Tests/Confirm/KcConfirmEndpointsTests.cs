// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Confirm;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Confirm;

/// <summary>
/// The confirmation over a real host: a yes holds for exactly what was shown, is given on the app's own page and needs no password.
/// </summary>
[TestFixture]
[NonParallelizable]
public class KcConfirmEndpointsTests
{
    private const string Own = "http://localhost";
    private const string Frame = "http://localhost:5600";
    private const string Extension = "chrome-extension://abcdefghijklmnopabcdefghijklmnop";
    private const string Item = "/api/common/confirm/" + FakeConfirmSource.Reference;
    private const string PageText = "page of the app";
    private const string AppPolicy = "default-src 'self'; frame-ancestors https://other.example.org";

    private FakeConfirmSource _source = null!;
    private RestrictedSessionStartupFilter _session = null!;
    private WebApplication? _app;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _source = new FakeConfirmSource();
        _session = new RestrictedSessionStartupFilter();
    }

    [TearDown]
    public async Task TearDown()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
            _app = null;
        }
    }

    [Test]
    public async Task What_was_shown_is_confirmed()
    {
        await StartAsync();
        var shown = await ShownAsync();

        shown.Title.ShouldBe("Send the draft?");
        shown.Text.ShouldBe("To: Alex\nHello");
        (await ConfirmAsync(shown.Tag, Own)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _source.Confirmed.ShouldBe([_source.Open!]);
    }

    [Test]
    public async Task What_one_window_was_shown_and_left_is_confirmed_on_another_page()
    {
        await StartAsync();
        await ShownAsync();
        _source.Confirmed.ShouldBeEmpty();

        var shownAgain = await ShownAsync();

        (await ConfirmAsync(shownAgain.Tag, Own)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _source.Confirmed.ShouldHaveSingleItem();
    }

    [TestCase("Another title", "To: Alex\nHello", "1")]
    [TestCase("Send the draft?", "To: Alex\nHello!", "1")]
    [TestCase("Send the draft?", "To: Alex\nHello", "2")]
    [TestCase("Send the draft?To: Alex\nHello", "", "1")]
    public async Task Another_title_text_or_version_is_not_confirmed(string title, string text, string version)
    {
        await StartAsync();
        var shown = await ShownAsync();
        _source.Open = new KcConfirmation(title, text, version);

        (await ConfirmAsync(shown.Tag, Own)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        _source.Confirmed.ShouldBeEmpty();
    }

    [Test]
    public async Task The_details_are_shown_apart_and_other_details_are_not_confirmed()
    {
        await StartAsync();
        _source.Open = _source.Open! with { Details = "Tool: send", DetailsOpen = true };
        var shown = await ShownAsync();
        (shown.Details, shown.DetailsOpen).ShouldBe(("Tool: send", true));
        _source.Open = _source.Open with { Details = "Tool: delete" };

        (await ConfirmAsync(shown.Tag, Own)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        _source.Confirmed.ShouldBeEmpty();
    }

    [TestCase(KcConfirmResult.Changed, HttpStatusCode.Conflict)]
    [TestCase(KcConfirmResult.Gone, HttpStatusCode.NotFound)]
    public async Task The_last_word_has_the_app(KcConfirmResult result, HttpStatusCode expected)
    {
        await StartAsync();
        _source.Result = result;

        (await ConfirmAsync((await ShownAsync()).Tag, Own)).StatusCode.ShouldBe(expected);
    }

    [Test]
    public async Task What_is_settled_shows_nothing_and_is_not_confirmed()
    {
        await StartAsync();
        var tag = (await ShownAsync()).Tag;
        _source.Open = null;

        (await _app!.GetTestClient().GetAsync(Item)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ConfirmAsync(tag, Own)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        _source.Confirmed.ShouldBeEmpty();
    }

    [Test]
    public async Task A_reference_with_other_characters_or_too_long_is_not_passed_on()
    {
        await StartAsync();
        foreach (var reference in new[] { "a.b", "a%20b", "a%0A", new string('a', 129) })
        {
            (await _app!.GetTestClient().GetAsync("/api/common/confirm/" + reference)).StatusCode.ShouldBe(HttpStatusCode.NotFound, reference);
        }

        _source.Asked.ShouldBeEmpty();
    }

    [TestCase(Frame, true)]
    [TestCase(null, true)]
    [TestCase(null, false)]
    [TestCase(Extension, false)]
    public async Task A_yes_is_given_on_the_own_page(string? origin, bool framed)
    {
        await StartAsync(framed: framed);
        var answer = await ConfirmAsync((await ShownAsync()).Tag, origin);

        answer.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        answer.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.OwnPageValue]);
        _source.Confirmed.ShouldBeEmpty();
    }

    [Test]
    public async Task A_restricted_session_confirms_nothing()
    {
        await StartAsync();
        var tag = (await ShownAsync()).Tag;
        _session.Restricted = true;

        (await ConfirmAsync(tag, Own)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await _app!.GetTestClient().GetAsync(Item)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _source.Confirmed.ShouldBeEmpty();
    }

    [TestCase("/modal")]
    [TestCase("/modal/other")]
    [TestCase("/modal/confirm/more")]
    [TestCase("//modal/confirm")]
    [TestCase("/modal;x=1/confirm")]
    [TestCase("/MODAL/other")]
    public async Task Another_kind_is_an_empty_answer(string path)
    {
        await StartAsync();

        var answer = await GetAsync(path);

        answer.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await answer.Content.ReadAsStringAsync()).ShouldBeEmpty();
        (await _app!.GetTestClient().GetStringAsync(KcConfirmRoutes.Page + "?id=1&ref=draft-1&window=1")).ShouldBe(PageText);
        (await _app!.GetTestClient().GetStringAsync("/modals")).ShouldBe(PageText);
    }

    [TestCase(KcConfirmRoutes.Page)]
    [TestCase("/modal/other")]
    [TestCase("//modal/confirm")]
    [TestCase("/modal;x=1/confirm")]
    public async Task The_page_is_shown_in_a_window_of_its_own_alone(string path)
    {
        await StartAsync();

        var headers = (await GetAsync(path)).Headers;

        headers.GetValues("X-Frame-Options").ShouldBe(["DENY"]);
        headers.GetValues(KcConfirmPage.OpenerPolicyHeaderName).ShouldBe([KcConfirmPage.OpenerPolicy]);
        headers.GetValues("Content-Security-Policy").ShouldBe(path == KcConfirmRoutes.Page ? [AppPolicy, KcConfirmPage.NoFrame] : [KcConfirmPage.NoFrame]);
        var other = (await _app!.GetTestClient().GetAsync("/other")).Headers;
        other.Contains(KcConfirmPage.OpenerPolicyHeaderName).ShouldBeFalse();
        other.GetValues("Content-Security-Policy").ShouldBe([AppPolicy]);
    }

    [Test]
    public async Task Without_a_source_the_paths_belong_to_the_app_and_mapping_stops()
    {
        await StartAsync(withSource: false);

        (await _app!.GetTestClient().GetStringAsync("/modal/other")).ShouldBe(PageText);
        Should.Throw<InvalidOperationException>(() => _app!.MapCogiArtCommonConfirm((_, _) => { }))
            .Message.ShouldBe(KcConfirmEndpoints.SourceMissingMessage);
    }

    [Test]
    public async Task Every_writing_route_states_its_kind()
    {
        await StartAsync();

        KcWriteKinds.Unclassified(_app!.Services.GetRequiredService<EndpointDataSource>().Endpoints).ShouldBeEmpty();
    }

    [Test]
    public async Task The_policy_of_the_server_mode_stays_beside_the_one_of_the_page()
    {
        const string configured = "default-src 'self'";
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.Configure<CogiArtCommonOptions>(options => options.Hosting.ContentSecurityPolicy = configured);
        _app = builder.Build();
        KcConfirmPage.KeepToItself(_app);
        _app.UseMiddleware<KcSecurityHeadersMiddleware>();
        _app.Run(context => context.Response.WriteAsync(PageText));
        await _app.StartAsync();

        var headers = (await GetAsync(KcConfirmRoutes.Page)).Headers;

        headers.GetValues("Content-Security-Policy").ShouldBe([configured, KcConfirmPage.NoFrame]);
        headers.GetValues("X-Frame-Options").ShouldBe(["DENY"]);
    }

    // An address that begins with two slashes would name a host.
    private async Task<HttpResponseMessage> GetAsync(string path)
    {
        var address = path.StartsWith("//", StringComparison.Ordinal) ? new Uri(Own + path) : new Uri(path, UriKind.Relative);
        return await _app!.GetTestClient().GetAsync(address);
    }

    private async Task<KcConfirmSummary> ShownAsync()
    {
        var answer = await _app!.GetTestClient().GetAsync(Item);
        answer.StatusCode.ShouldBe(HttpStatusCode.OK);
        answer.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        return (await answer.Content.ReadFromJsonAsync<KcConfirmSummary>()).ShouldNotBeNull();
    }

    private Task<HttpResponseMessage> ConfirmAsync(string? tag, string? origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Item) { Content = JsonContent.Create(new { tag }) };
        request.Headers.Add("Sec-Fetch-Site", "same-origin");
        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        return _app!.GetTestClient().SendAsync(request);
    }

    private async Task StartAsync(bool withSource = true, bool framed = true)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddDbContext<ProfileTestDbContext>(
            options => options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        builder.Services.AddCogiArtCommon<ProfileTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Profile.Enabled = true;
            options.Hosting.FrameOrigins = framed ? [Frame] : [];
            options.Hosting.AllowedOrigins = [Extension];
        });
        builder.Services.AddSingleton<IStartupFilter>(_session);
        if (withSource)
        {
            builder.Services.AddSingleton<IKcConfirmSource>(_source);
        }

        _app = builder.Build();
        if (withSource)
        {
            _app.MapCogiArtCommonConfirm((_, _) => { });
        }

        _app.MapFallback(context =>
        {
            context.Response.Headers.ContentSecurityPolicy = AppPolicy;
            context.Response.Headers.XFrameOptions = "SAMEORIGIN";
            return context.Response.WriteAsync(PageText);
        }).WithWriteKind(KcWriteKind.Ordinary);
        await _app.StartAsync();
    }
}
