// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Testing;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>A provider whose address a check moved, or that a check added, rests until the owner confirms where it points now.</summary>
[TestFixture]
public class AppLinkProviderRestTests
{
    private const string Old = "https://api.example.com/v1/";
    private const string Moved = "https://elsewhere.example.com/v1/";

    private LlmProviderRest _rest = null!;

    [SetUp]
    public void SetUp() => _rest = new LlmProviderRest(new FakeSharedSectionStore(new FakeSharedContent()));

    [TestCase(Old, Moved, true)]
    [TestCase(Old, "http://api.example.com/v1/", true)]
    [TestCase(Old, "https://api.example.com:8443/v1/", true)]
    [TestCase(Old, "https://api.example.com/v2/", false)]
    [TestCase("http://localhost:11434/v1/", Moved, true)]
    [TestCase(Old, "http://127.0.0.1:11434/v1/", false)]
    [TestCase(Old, "http://192.168.0.10:11434/v1/", true)]
    public async Task A_moved_origin_rests_and_a_local_one_never(string before, string after, bool rests)
    {
        await RecordAsync(before, after);

        (await RestsAsync(after)).ShouldBe(rests);
    }

    [Test]
    public async Task A_provider_at_the_makers_own_address_rests_and_can_be_confirmed()
    {
        var added = Provider(null);
        await _rest.RecordAsync(new Dictionary<string, string?>(), [added], CancellationToken.None);

        var shown = (await _rest.ListAsync([added], CancellationToken.None)).ShouldHaveSingleItem();
        shown.Host.ShouldBe(LlmProviderRest.MakerOrigin);
        (await _rest.ConfirmAsync(Id, shown.Host, [added], CancellationToken.None)).ShouldBeTrue();
    }

    [Test]
    public async Task A_provider_a_check_added_rests()
    {
        await _rest.RecordAsync(new Dictionary<string, string?>(), [Provider(Moved)], CancellationToken.None);

        (await RestsAsync(Moved)).ShouldBeTrue();
    }

    [Test]
    public async Task Moving_back_to_the_confirmed_address_ends_the_rest_also_after_two_moves()
    {
        await RecordAsync(Old, Moved);
        await RecordAsync(Moved, "https://third.example.com/v1/");
        await RecordAsync("https://third.example.com/v1/", Old);

        (await RestsAsync(Old)).ShouldBeFalse();
    }

    [Test]
    public async Task With_an_entry_everything_but_the_confirmed_address_rests()
    {
        await RecordAsync(Old, Moved);

        (await RestsAsync("https://third.example.com/v1/")).ShouldBeTrue();
        (await RestsAsync(Old)).ShouldBeFalse();
    }

    [Test]
    public async Task Only_the_shown_address_confirms()
    {
        await RecordAsync(Old, Moved);

        (await _rest.ConfirmAsync(Id, "https://api.example.com", [Provider(Moved)], CancellationToken.None)).ShouldBeFalse();
        var shown = (await _rest.ListAsync([Provider(Moved)], CancellationToken.None)).ShouldHaveSingleItem();
        shown.Host.ShouldBe("https://elsewhere.example.com");
        (await _rest.ConfirmAsync(Id, shown.Host, [Provider(Moved)], CancellationToken.None)).ShouldBeTrue();

        (await RestsAsync(Moved)).ShouldBeFalse();
    }

    private const string Id = "openai";

    private static LlmProviderSetting Provider(string? address) =>
        new() { ProviderId = Id, ProviderName = "OpenAI", BaseUrl = address, IsEnabled = true, IsShared = true };

    private Task RecordAsync(string before, string after) =>
        _rest.RecordAsync(new Dictionary<string, string?> { [Id] = before }, [Provider(after)], CancellationToken.None);

    private Task<bool> RestsAsync(string address) => _rest.IsRestingAsync(Provider(address), CancellationToken.None);
}
