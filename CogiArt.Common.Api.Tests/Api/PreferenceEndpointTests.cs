// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Preferences;
using CogiArt.Common.Api.Tests.Integration;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Api;

[TestFixture]
[NonParallelizable]
public class PreferenceEndpointTests
{
    private TestHost _host = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _host = await TestHost.StartAsync([UiLanguages.De, UiLanguages.En]);
    }

    [TearDown]
    public ValueTask TearDown() => _host.DisposeAsync();

    [Test]
    public async Task Get_without_stored_values_answers_nulls()
    {
        var body = await _host.Client.GetStringAsync("api/preferences");

        body.ShouldBe("""{"theme":null,"language":null}""");
    }

    [Test]
    public async Task Put_theme_stores_it()
    {
        var response = await _host.Client.PutAsJsonAsync("api/preferences/theme", new { theme = UiThemes.Dark });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _host.Client.GetStringAsync("api/preferences")).ShouldBe("""{"theme":"dark","language":null}""");
    }

    [Test]
    public async Task Put_unknown_theme_is_refused_with_the_field_key()
    {
        var response = await _host.Client.PutAsJsonAsync("api/preferences/theme", new { theme = "pink" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorKeys(response)).ShouldBe(["Theme"]);
    }

    [Test]
    public async Task Put_language_the_app_does_not_support_is_refused()
    {
        var response = await _host.Client.PutAsJsonAsync("api/preferences/language", new { language = UiLanguages.Fr });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorKeys(response)).ShouldBe(["Language"]);
    }

    [Test]
    public void Endpoint_kinds_are_read_write_write()
    {
        _host.Kinds.ShouldBe([KcEndpointKind.Read, KcEndpointKind.Write, KcEndpointKind.Write]);
    }

    private static async Task<List<string>> ErrorKeys(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("errors").EnumerateObject().Select(error => error.Name).ToList();
    }
}
