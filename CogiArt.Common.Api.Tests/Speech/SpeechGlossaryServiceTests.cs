// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Shared;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// The name list service: the app's built-in rules are merged per term (mishearings of every language, repeats dropped regardless of
/// letter case) and ordered by term, and an app without built-ins lists none; adding stops at the most entries, cleans the input and
/// stamps the clock's time; changing an unknown id, or one that vanished before the write, is NotFound; removing says whether there
/// was such an entry.
/// </summary>
[TestFixture]
public class SpeechGlossaryServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 30, 0, TimeSpan.Zero);

    private FakeSpeechGlossaryRepository _repository = null!;
    private CogiArtCommonOptions _options = null!;
    private ManualTimeProvider _time = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechGlossaryRepository();
        _options = new CogiArtCommonOptions();
        _time = new ManualTimeProvider(Now);
    }

    [Test]
    public async Task Built_in_rules_are_merged_per_term_without_repeats_and_ordered_by_term()
    {
        _options.Speech.BuiltInGlossary =
        [
            new SpeechGlossaryRule("zeta", ["Zetta"]),
            new SpeechGlossaryRule("Alpha", ["Alfa", "Alpa"], new HashSet<string> { "de" }),
            new SpeechGlossaryRule("Beta", []),
            new SpeechGlossaryRule("Alpha", ["alfa", "Allfa"]),
        ];

        var summary = await CreateService().GetAsync(CancellationToken.None);

        summary.BuiltIn.Select(entry => entry.Term).ShouldBe(["Alpha", "Beta", "zeta"]);
        summary.BuiltIn[0].Mishearings.ShouldBe(["Alfa", "Alpa", "Allfa"]);
        summary.BuiltIn[1].Mishearings.ShouldBeEmpty();
        summary.Own.ShouldBeEmpty();
    }

    [Test]
    public async Task An_app_without_built_ins_lists_none_and_the_owner_entries_as_stored()
    {
        var id = Guid.NewGuid();
        _repository.Entries.Add(new SpeechGlossaryEntry { Id = id, Term = "Rösti Bar", Mishearings = ["Rösti Baar"] });

        var summary = await CreateService().GetAsync(CancellationToken.None);

        summary.BuiltIn.ShouldBeEmpty();
        summary.Own.ShouldHaveSingleItem().ShouldBe(new SpeechGlossaryEntrySummary(id, "Rösti Bar", summary.Own[0].Mishearings));
        summary.Own[0].Mishearings.ShouldBe(["Rösti Baar"]);
    }

    [Test]
    public async Task An_added_entry_is_cleaned_and_stamped_with_the_clock()
    {
        var result = await CreateService().AddAsync(
            new SpeechGlossaryEntryInput { Term = "  Café\u202E Olten ", Mishearings = ["Kafe Olten", "kafe olten", "café olten"] },
            CancellationToken.None);

        result.Outcome.ShouldBe(SpeechGlossaryWriteOutcome.Saved);
        result.Entry.ShouldNotBeNull();
        result.Entry.Term.ShouldBe("Café Olten");
        result.Entry.Mishearings.ShouldBe(["Kafe Olten"]);
        var stored = _repository.Entries.ShouldHaveSingleItem();
        stored.Id.ShouldBe(result.Entry.Id);
        stored.CreatedUtc.ShouldBe(Now.UtcDateTime);
        stored.UpdatedUtc.ShouldBe(Now.UtcDateTime);
    }

    [Test]
    public async Task A_full_list_refuses_one_more_entry_before_the_input_is_checked()
    {
        for (var index = 0; index < SpeechGlossaryLimits.MaxOwnEntries; index++)
        {
            _repository.Entries.Add(new SpeechGlossaryEntry { Id = Guid.NewGuid(), Term = $"Name {index}" });
        }

        var result = await CreateService().AddAsync(new SpeechGlossaryEntryInput { Term = "   " }, CancellationToken.None);

        result.ShouldBe(new SpeechGlossaryWriteResult(SpeechGlossaryWriteOutcome.LimitReached));
        _repository.Entries.Count.ShouldBe(SpeechGlossaryLimits.MaxOwnEntries);
    }

    [TestCase("   ", null, SpeechGlossaryWriteOutcome.TermNotValid)]
    [TestCase("Name", " ", SpeechGlossaryWriteOutcome.MishearingNotValid)]
    [TestCase("taken", null, SpeechGlossaryWriteOutcome.TermTaken)]
    public async Task A_refused_entry_stores_nothing(string term, string? mishearing, SpeechGlossaryWriteOutcome outcome)
    {
        _repository.Entries.Add(new SpeechGlossaryEntry { Id = Guid.NewGuid(), Term = "Taken" });

        var result = await CreateService().AddAsync(
            new SpeechGlossaryEntryInput { Term = term, Mishearings = mishearing is null ? null : [mishearing] }, CancellationToken.None);

        result.ShouldBe(new SpeechGlossaryWriteResult(outcome));
        _repository.Entries.ShouldHaveSingleItem();
    }

    [Test]
    public async Task A_change_keeps_its_own_term_in_another_case_and_stamps_the_clock()
    {
        var id = Guid.NewGuid();
        _repository.Entries.Add(new SpeechGlossaryEntry { Id = id, Term = "Café Olten" });

        var result = await CreateService().UpdateAsync(
            id, new SpeechGlossaryEntryInput { Term = "café olten", Mishearings = ["Kafe"] }, CancellationToken.None);

        result.Outcome.ShouldBe(SpeechGlossaryWriteOutcome.Saved);
        result.Entry.ShouldBe(new SpeechGlossaryEntrySummary(id, "café olten", result.Entry!.Mishearings));
        var stored = _repository.Entries.ShouldHaveSingleItem();
        stored.Term.ShouldBe("café olten");
        stored.Mishearings.ShouldBe(["Kafe"]);
        stored.UpdatedUtc.ShouldBe(Now.UtcDateTime);
    }

    [Test]
    public async Task A_change_of_an_unknown_id_is_not_found()
    {
        var result = await CreateService().UpdateAsync(Guid.NewGuid(), new SpeechGlossaryEntryInput { Term = "Name" }, CancellationToken.None);

        result.ShouldBe(new SpeechGlossaryWriteResult(SpeechGlossaryWriteOutcome.NotFound));
    }

    [Test]
    public async Task A_change_of_an_entry_that_vanished_before_the_write_is_not_found()
    {
        var id = Guid.NewGuid();
        _repository.Entries.Add(new SpeechGlossaryEntry { Id = id, Term = "Name" });
        _repository.LoseUpdates = true;

        var result = await CreateService().UpdateAsync(id, new SpeechGlossaryEntryInput { Term = "Other" }, CancellationToken.None);

        result.ShouldBe(new SpeechGlossaryWriteResult(SpeechGlossaryWriteOutcome.NotFound));
    }

    [Test]
    public async Task A_removal_says_whether_there_was_such_an_entry()
    {
        var id = Guid.NewGuid();
        _repository.Entries.Add(new SpeechGlossaryEntry { Id = id, Term = "Name" });
        var service = CreateService();

        (await service.DeleteAsync(id, CancellationToken.None)).ShouldBeTrue();
        (await service.DeleteAsync(id, CancellationToken.None)).ShouldBeFalse();
        _repository.Entries.ShouldBeEmpty();
    }

    private SpeechGlossaryService CreateService() => new(
        _repository, Options.Create(_options), _time, new SharedGlossaryReader(new NoAppLinkSharedContent()));
}
