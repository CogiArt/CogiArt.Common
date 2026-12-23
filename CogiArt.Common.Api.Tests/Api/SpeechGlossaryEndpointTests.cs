// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Api;

/// <summary>
/// The name list routes on a host like an including app's: the app's built-in names are listed read only (merged per term), the owner
/// adds, changes and removes entries (cleaned, mishearings without repeats), a refused entry names the field and repeats nothing of the
/// body, a full list is a 409, an unknown id a 404, a body over the limit a 413, and the routes report their kinds.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SpeechGlossaryEndpointTests
{
    private const string GlossaryPath = "/api/speech/glossary";
    private const string ErrorsProperty = "errors";
    private const string JsonMediaType = "application/json";
    private const string TextMediaType = "text/plain";
    private const string ProblemMediaType = "application/problem+json";
    private const string Marker = "glossary-marker-7d1c";

    private TestHost _host = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _host = await TestHost.StartSpeechAsync(speech => speech.BuiltInGlossary = SpeechGlossaryBuiltIns.All);
        _client = _host.Client;
    }

    [OneTimeTearDown]
    public ValueTask OneTimeTearDown() => _host.DisposeAsync();

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _host.Logs.Clear();
    }

    [Test]
    public async Task An_empty_list_shows_the_built_in_names_with_their_mishearings_merged_per_term()
    {
        var list = await GetAsync();

        list.EnumerateObject().Select(property => property.Name).ShouldBe(["builtIn", "own", "shared"]);
        list.GetProperty("own").GetArrayLength().ShouldBe(0);
        var builtIn = list.GetProperty("builtIn").EnumerateArray().ToList();
        var merged = builtIn.Single(entry => entry.GetProperty("term").GetString() == "Auditus");
        merged.EnumerateObject().Select(property => property.Name).ShouldBe(["term", "mishearings"]);
        merged.GetProperty("mishearings").EnumerateArray().Select(value => value.GetString())
            .ShouldBe(["Distel", "die Style", "Distil", "Dis Till", "Destill"]);
        builtIn.Select(entry => entry.GetProperty("term").GetString()!)
            .ShouldBe(builtIn.Select(entry => entry.GetProperty("term").GetString()!).OrderBy(term => term, StringComparer.OrdinalIgnoreCase));
    }

    [Test]
    public async Task An_app_without_built_ins_lists_an_empty_built_in_line()
    {
        await using var host = await TestHost.StartSpeechAsync();

        var list = JsonDocument.Parse(await host.Client.GetStringAsync(GlossaryPath)).RootElement;

        list.GetProperty("builtIn").GetArrayLength().ShouldBe(0);
        list.GetProperty("own").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task An_added_entry_is_cleaned_listed_changed_and_removed()
    {
        var response = await _client.PostAsJsonAsync(
            GlossaryPath, new { term = "  Rösti\u202E Bar ", mishearings = new[] { "Rösti Baar", "rösti baar", "Rösti Bar", " Rosti Bar " } });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.Location.ShouldBeNull();
        var created = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        created.EnumerateObject().Select(property => property.Name).ShouldBe(["id", "term", "mishearings", "overridden"]);
        created.GetProperty("term").GetString().ShouldBe("Rösti Bar");
        created.GetProperty("mishearings").EnumerateArray().Select(value => value.GetString()).ShouldBe(["Rösti Baar", "Rosti Bar"]);
        var id = created.GetProperty("id").GetGuid();
        (await GetAsync()).GetProperty("own").EnumerateArray().Single().GetProperty("id").GetGuid().ShouldBe(id);

        var changedResponse = await _client.PutAsJsonAsync($"{GlossaryPath}/{id}", new { term = "Rösti-Bar", mishearings = Array.Empty<string>() });
        changedResponse.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await changedResponse.Content.ReadAsStringAsync()).ShouldBeEmpty();
        var changed = (await GetAsync()).GetProperty("own").EnumerateArray().Single();
        changed.GetProperty("term").GetString().ShouldBe("Rösti-Bar");
        changed.GetProperty("mishearings").GetArrayLength().ShouldBe(0);

        (await _client.DeleteAsync($"{GlossaryPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetAsync()).GetProperty("own").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_term_already_in_the_list_is_refused_without_regard_to_letter_case_and_another_entry_may_not_take_it()
    {
        (await _client.PostAsJsonAsync(GlossaryPath, new { term = "Rösti Bar" })).StatusCode.ShouldBe(HttpStatusCode.Created);
        var second = await _client.PostAsJsonAsync(GlossaryPath, new { term = "Café Olten" });
        var secondId = JsonDocument.Parse(await second.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        await ShouldBeRefusedWithAsync(await _client.PostAsJsonAsync(GlossaryPath, new { term = "rösti bar" }), "Term", SpeechGlossaryErrorTexts.TermTaken);
        await ShouldBeRefusedWithAsync(
            await _client.PutAsJsonAsync($"{GlossaryPath}/{secondId}", new { term = "RÖSTI BAR" }), "Term", SpeechGlossaryErrorTexts.TermTaken);
        (await _client.PutAsJsonAsync($"{GlossaryPath}/{secondId}", new { term = "café olten" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [TestCase("{}", "Term")]
    [TestCase("{\"term\":\"   \"}", "Term")]
    [TestCase("{\"term\":\"\\u202E\"}", "Term")]
    [TestCase("{\"term\":\"Name\",\"mishearings\":[\"  \"]}", "Mishearings")]
    public async Task An_empty_term_or_mishearing_is_refused_with_the_field_key(string body, string key)
    {
        var response = await _client.PostAsync(GlossaryPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

        await ShouldBeRefusedWithAsync(response, key);
    }

    [Test]
    public async Task Too_long_values_and_too_many_mishearings_are_refused_and_nothing_of_the_body_is_repeated()
    {
        var longValue = Marker + new string('x', SpeechGlossaryLimits.MaxTermLength);

        await ShouldBeRefusedWithAsync(await _client.PostAsJsonAsync(GlossaryPath, new { term = longValue }), "Term");
        await ShouldBeRefusedWithAsync(
            await _client.PostAsJsonAsync(GlossaryPath, new { term = "Name", mishearings = new[] { longValue } }),
            "Mishearings",
            SpeechGlossaryErrorTexts.MishearingNotValid);
        await ShouldBeRefusedWithAsync(
            await _client.PostAsJsonAsync(
                GlossaryPath,
                new { term = "Name", mishearings = Enumerable.Range(0, SpeechGlossaryLimits.MaxMishearings + 1).Select(index => $"m{index}") }),
            "Mishearings");
        (await GetAsync()).GetProperty("own").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_full_list_refuses_one_more_entry_with_409()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            for (var index = 0; index < SpeechGlossaryLimits.MaxOwnEntries; index++)
            {
                context.Set<SpeechGlossaryEntry>().Add(new SpeechGlossaryEntry
                {
                    Id = Guid.NewGuid(), Term = $"Name {index}", CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow,
                });
            }

            await context.SaveChangesAsync();
        }

        var response = await _client.PostAsJsonAsync(GlossaryPath, new { term = "One more" });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await ShouldBeClientProblemAsync(response, (int)HttpStatusCode.Conflict, "Conflict");
    }

    [Test]
    public async Task An_unknown_id_is_404_for_a_change_and_a_removal()
    {
        var id = Guid.NewGuid();

        var changed = await _client.PutAsJsonAsync($"{GlossaryPath}/{id}", new { term = "Name" });
        changed.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await ShouldBeClientProblemAsync(changed, (int)HttpStatusCode.NotFound, "Not Found");

        var removed = await _client.DeleteAsync($"{GlossaryPath}/{id}");
        removed.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await ShouldBeClientProblemAsync(removed, (int)HttpStatusCode.NotFound, "Not Found");
    }

    [Test]
    public async Task A_body_over_the_limit_is_refused_with_413()
    {
        var body = $"{{\"term\":\"{Marker}{new string('a', SpeechGlossaryLimits.MaxBodyBytes)}\"}}";

        var response = await _client.PostAsync(GlossaryPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(Marker);
        (await GetAsync()).GetProperty("own").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_change_over_the_limit_without_a_length_is_413_and_changes_nothing()
    {
        var created = await _client.PostAsJsonAsync(GlossaryPath, new { term = "Name" });
        var id = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();
        var body = $"{{\"term\":\"{new string('a', SpeechGlossaryLimits.MaxBodyBytes)}\"}}";
        using var content = new StreamContent(new NonSeekableStream(Encoding.UTF8.GetBytes(body)));
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(JsonMediaType);

        var response = await _client.PutAsync($"{GlossaryPath}/{id}", content);

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await GetAsync()).GetProperty("own").EnumerateArray().Single().GetProperty("term").GetString().ShouldBe("Name");
    }

    [Test]
    public async Task A_body_without_a_json_content_type_is_415()
    {
        var response = await _client.PostAsync(GlossaryPath, new StringContent("{\"term\":\"Name\"}", Encoding.UTF8, TextMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
        (await GetAsync()).GetProperty("own").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task The_glossary_endpoints_report_Read_Write_Destructive_Destructive()
    {
        await using var host = await TestHost.StartSpeechAsync();

        host.SpeechKindsByRoute.Where(entry => entry.Route.StartsWith(GlossaryPath.TrimStart('/'), StringComparison.Ordinal))
            .Select(entry => $"{entry.Method} {entry.Route} {entry.Kind}")
            .ShouldBe(
            [
                "GET api/speech/glossary Read",
                "POST api/speech/glossary Write",
                "PUT api/speech/glossary/{id:guid} Destructive",
                "DELETE api/speech/glossary/{id:guid} Destructive",
            ]);
    }

    private async Task<JsonElement> GetAsync() => JsonDocument.Parse(await _client.GetStringAsync(GlossaryPath)).RootElement;

    private static async Task ShouldBeRefusedWithAsync(HttpResponseMessage response, string key, string? text = null)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync();
        body.ShouldNotContain(Marker);
        var errors = JsonDocument.Parse(body).RootElement.GetProperty(ErrorsProperty);
        errors.EnumerateObject().Select(property => property.Name).ShouldContain(key);
        if (text is not null)
        {
            errors.GetProperty(key).EnumerateArray().Select(value => value.GetString()).ShouldBe([text]);
        }
    }

    private static async Task ShouldBeClientProblemAsync(HttpResponseMessage response, int status, string title)
    {
        response.Content.Headers.ContentType?.MediaType.ShouldBe(ProblemMediaType);
        var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        problem.GetProperty("status").GetInt32().ShouldBe(status);
        problem.GetProperty("title").GetString().ShouldBe(title);
        problem.GetProperty("type").GetString().ShouldStartWith("https://tools.ietf.org/html/rfc9110#section-15.5.");
        problem.TryGetProperty("traceId", out _).ShouldBeTrue();
        problem.TryGetProperty(ErrorsProperty, out _).ShouldBeFalse();
    }
}
