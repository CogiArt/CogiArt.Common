// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Shared;
using CogiArt.Common.Api.Speech.Cleanup;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.Speech.PostProcess;
using CogiArt.Common.Api.Speech.Transcription;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// The refiner always applies the name list (the owner's entries before the built-in ones of the options), asks for the local cleanup
/// and the AI correction only when each is asked for; both get the terms of the list. A cleanup that changes the text is the result
/// (with the text before it) and the correction is not asked on top; a cleanup that changes nothing, gives nothing or fails leaves the
/// correction exactly as without it. A correction that gives nothing or fails keeps the text of the name list. The correction outcome
/// follows the rules of the plan (table test). Cleanup and correction share one deadline: the correction gets what the cleanup left,
/// is not started below the minimum, and a step that ignores its cancellation is still cut off at its limit (fake time, no sleeps).
/// </summary>
[TestFixture]
public class SpeechTranscriptRefinerTests
{
    private const string German = "de";
    private const string CorrectionModel = "correction-model-1";

    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    private ISpeechGlossaryRepository _glossary = null!;
    private readonly FakeSharedContent _shared = new();
    private ISpeechAiCorrector _corrector = null!;
    private ISpeechCleaner _cleaner = null!;
    private List<SpeechGlossaryEntry> _own = null!;
    private ManualTimeProvider _time = null!;

    [SetUp]
    public void SetUp()
    {
        _own = [];
        _time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        _glossary = Substitute.For<ISpeechGlossaryRepository>();
        _glossary.ListAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult<IReadOnlyList<SpeechGlossaryEntry>>(_own));
        _corrector = Substitute.For<ISpeechAiCorrector>();
        _corrector.CorrectAsync(default!, default!, default!, default, default, default).ReturnsForAnyArgs(SpeechStepResult.Skipped);
        _cleaner = Substitute.For<ISpeechCleaner>();
        _cleaner.CleanAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(SpeechStepResult.Skipped);
    }

    [Test]
    public async Task Without_the_wish_of_the_caller_only_the_name_list_applies_and_no_model_is_asked()
    {
        var refined = await Create().RefineAsync("Was kann Distel", German, false, false, CancellationToken.None);

        refined.ShouldBe(new RefinedTranscript("Was kann Auditus", null, SpeechCorrectionOutcomes.Skipped));
        await _corrector.DidNotReceiveWithAnyArgs().CorrectAsync(default!, default!, default!, default, default, default);
        await _cleaner.DidNotReceiveWithAnyArgs().CleanAsync(default!, default!, default!, default, default);
    }

    [Test]
    public async Task An_owner_entry_rewrites_its_mishearing_before_the_built_in_one()
    {
        _own.Add(new SpeechGlossaryEntry { Id = Guid.NewGuid(), Term = "Dieter Distel", Mishearings = ["Distel"] });

        (await Create().RefineAsync("Was kann Distel", German, false, false, CancellationToken.None)).Text.ShouldBe("Was kann Dieter Distel");
    }

    [Test]
    public async Task With_the_wish_the_correction_gets_the_text_of_the_name_list_and_all_terms()
    {
        _own.Add(new SpeechGlossaryEntry { Id = Guid.NewGuid(), Term = "Hostpoint-Konto", Mishearings = [] });
        _corrector.CorrectAsync("Frag Qwen", German, Arg.Any<IReadOnlyList<string>>(), Arg.Any<TimeSpan>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
            .Returns(new SpeechStepResult("Frag Qwen.", SpeechStepOutcome.Changed, CorrectionModel));

        var refined = await Create().RefineAsync("Frag Quen", German, true, false, CancellationToken.None);

        refined.Text.ShouldBe("Frag Qwen.");
        refined.Correction.ShouldBe(SpeechCorrectionOutcomes.Corrected);
        refined.CorrectionModelId.ShouldBe(CorrectionModel);
        await _corrector.Received(1).CorrectAsync(
            "Frag Qwen",
            German,
            Arg.Is<IReadOnlyList<string>>(terms => terms[0] == "Hostpoint-Konto" && terms.Contains("Qwen")
                && terms.Count(term => term == "Auditus") == 1),
            SpeechPostProcessingLimits.Deadline,
            Arg.Any<Action<string>?>(),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_failure_of_the_correction_step_keeps_the_text_of_the_name_list()
    {
        _corrector.CorrectAsync(default!, default!, default!, default, default, default)
            .ReturnsForAnyArgs<Task<SpeechStepResult>>(_ => throw new InvalidOperationException("db"));

        (await Create().RefineAsync("Frag Quen", German, true, false, CancellationToken.None))
            .ShouldBe(new RefinedTranscript("Frag Qwen", null, SpeechCorrectionOutcomes.UncorrectedError));
    }

    [Test]
    public async Task A_failure_of_the_name_list_keeps_the_recognised_text_and_asks_no_model()
    {
        _glossary.ListAsync(default).ReturnsForAnyArgs<Task<IReadOnlyList<SpeechGlossaryEntry>>>(_ => throw new InvalidOperationException("db"));

        (await Create().RefineAsync("Frag Quen", German, true, true, CancellationToken.None))
            .ShouldBe(new RefinedTranscript("Frag Quen", null, SpeechCorrectionOutcomes.UncorrectedError));

        await _corrector.DidNotReceiveWithAnyArgs().CorrectAsync(default!, default!, default!, default, default, default);
        await _cleaner.DidNotReceiveWithAnyArgs().CleanAsync(default!, default!, default!, default, default);
    }

    [Test]
    public async Task A_correction_that_gives_nothing_keeps_the_text_of_the_name_list()
    {
        (await Create().RefineAsync("Frag Quen", German, true, false, CancellationToken.None))
            .ShouldBe(new RefinedTranscript("Frag Qwen", null, SpeechCorrectionOutcomes.Skipped));
    }

    [Test]
    public async Task An_empty_text_is_returned_as_it_is_without_reading_anything()
    {
        (await Create().RefineAsync(string.Empty, German, true, false, CancellationToken.None)).Text.ShouldBe(string.Empty);

        await _glossary.DidNotReceiveWithAnyArgs().ListAsync(default);
    }

    [Test]
    public async Task An_accepted_cleanup_is_the_result_with_the_text_before_it_and_the_correction_is_not_asked()
    {
        _cleaner.CleanAsync("ähm frag Qwen", German, Arg.Any<IReadOnlyList<string>>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new SpeechStepResult("Frag Qwen.", SpeechStepOutcome.Changed));

        var refined = await Create().RefineAsync("ähm frag Quen", German, true, true, CancellationToken.None);

        refined.ShouldBe(new RefinedTranscript("Frag Qwen.", "ähm frag Qwen", SpeechCorrectionOutcomes.Corrected));
        await _cleaner.Received(1).CleanAsync(
            "ähm frag Qwen", German, Arg.Is<IReadOnlyList<string>>(terms => terms.Contains("Qwen")), SpeechPostProcessingLimits.Deadline,
            Arg.Any<CancellationToken>());
        await _corrector.DidNotReceiveWithAnyArgs().CorrectAsync(default!, default!, default!, default, default, default);
    }

    [Test]
    public async Task A_cleanup_that_changes_nothing_gives_no_text_before_it_and_counts_as_corrected()
    {
        _cleaner.CleanAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(new SpeechStepResult(null, SpeechStepOutcome.Unchanged));

        (await Create().RefineAsync("Frag Quen", German, false, true, CancellationToken.None))
            .ShouldBe(new RefinedTranscript("Frag Qwen", null, SpeechCorrectionOutcomes.Corrected));
    }

    [Test]
    public async Task A_cleanup_that_gives_nothing_leaves_the_correction_exactly_as_without_it()
    {
        _corrector.CorrectAsync("Frag Qwen", German, Arg.Any<IReadOnlyList<string>>(), Arg.Any<TimeSpan>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
            .Returns(new SpeechStepResult("Frag Qwen.", SpeechStepOutcome.Changed));

        (await Create().RefineAsync("Frag Quen", German, true, true, CancellationToken.None))
            .ShouldBe(new RefinedTranscript("Frag Qwen.", null, SpeechCorrectionOutcomes.Corrected));

        await _cleaner.ReceivedWithAnyArgs(1).CleanAsync(default!, default!, default!, default, default);
    }

    [Test]
    public async Task A_failing_cleanup_keeps_the_text_of_the_name_list_when_the_correction_is_off()
    {
        _cleaner.CleanAsync(default!, default!, default!, default, default)
            .ReturnsForAnyArgs<Task<SpeechStepResult>>(_ => throw new HttpRequestException("down"));

        (await Create().RefineAsync("Frag Quen", German, false, true, CancellationToken.None))
            .ShouldBe(new RefinedTranscript("Frag Qwen", null, SpeechCorrectionOutcomes.UncorrectedError));

        await _corrector.DidNotReceiveWithAnyArgs().CorrectAsync(default!, default!, default!, default, default, default);
    }

    [Test]
    public async Task Without_the_wish_for_the_cleanup_the_cleaner_is_never_asked()
    {
        await Create().RefineAsync("Frag Quen", German, true, false, CancellationToken.None);

        await _cleaner.DidNotReceiveWithAnyArgs().CleanAsync(default!, default!, default!, default, default);
    }

    [TestCase(false, false, null, null, "Frag Qwen", SpeechCorrectionOutcomes.Skipped)]
    [TestCase(false, true, SpeechStepOutcome.Changed, null, "Clean", SpeechCorrectionOutcomes.Corrected)]
    [TestCase(true, true, SpeechStepOutcome.Changed, null, "Clean", SpeechCorrectionOutcomes.Corrected)]
    [TestCase(false, true, SpeechStepOutcome.Unchanged, null, "Frag Qwen", SpeechCorrectionOutcomes.Corrected)]
    [TestCase(true, true, SpeechStepOutcome.Unchanged, SpeechStepOutcome.Changed, "Fixed", SpeechCorrectionOutcomes.Corrected)]
    [TestCase(true, true, SpeechStepOutcome.Unchanged, SpeechStepOutcome.Failed, "Frag Qwen", SpeechCorrectionOutcomes.Corrected)]
    [TestCase(true, false, null, SpeechStepOutcome.Changed, "Fixed", SpeechCorrectionOutcomes.Corrected)]
    [TestCase(true, false, null, SpeechStepOutcome.Unchanged, "Frag Qwen", SpeechCorrectionOutcomes.Corrected)]
    [TestCase(true, false, null, SpeechStepOutcome.Skipped, "Frag Qwen", SpeechCorrectionOutcomes.Skipped)]
    [TestCase(true, false, null, SpeechStepOutcome.TimedOut, "Frag Qwen", SpeechCorrectionOutcomes.UncorrectedTimeout)]
    [TestCase(true, false, null, SpeechStepOutcome.Failed, "Frag Qwen", SpeechCorrectionOutcomes.UncorrectedError)]
    [TestCase(true, true, SpeechStepOutcome.TimedOut, SpeechStepOutcome.Failed, "Frag Qwen", SpeechCorrectionOutcomes.UncorrectedTimeout)]
    [TestCase(true, true, SpeechStepOutcome.Failed, SpeechStepOutcome.Skipped, "Frag Qwen", SpeechCorrectionOutcomes.UncorrectedError)]
    [TestCase(true, true, SpeechStepOutcome.Skipped, SpeechStepOutcome.Skipped, "Frag Qwen", SpeechCorrectionOutcomes.Skipped)]
    [TestCase(false, true, SpeechStepOutcome.Skipped, null, "Frag Qwen", SpeechCorrectionOutcomes.Skipped)]
    [TestCase(false, true, SpeechStepOutcome.TimedOut, null, "Frag Qwen", SpeechCorrectionOutcomes.UncorrectedTimeout)]
    public async Task Refiner_maps_every_step_combination_to_its_correction(
        bool correct, bool cleanup, SpeechStepOutcome? cleaned, SpeechStepOutcome? corrected, string text, string correction)
    {
        if (cleaned is { } cleanOutcome)
        {
            _cleaner.CleanAsync(default!, default!, default!, default, default)
                .ReturnsForAnyArgs(new SpeechStepResult(cleanOutcome == SpeechStepOutcome.Changed ? "Clean" : null, cleanOutcome));
        }

        if (corrected is { } correctOutcome)
        {
            _corrector.CorrectAsync(default!, default!, default!, default, default, default)
                .ReturnsForAnyArgs(new SpeechStepResult(correctOutcome == SpeechStepOutcome.Changed ? "Fixed" : null, correctOutcome));
        }

        var refined = await Create().RefineAsync("Frag Quen", German, correct, cleanup, CancellationToken.None);

        refined.Text.ShouldBe(text);
        refined.Correction.ShouldBe(correction);
        if (cleaned == SpeechStepOutcome.Changed)
        {
            await _corrector.DidNotReceiveWithAnyArgs().CorrectAsync(default!, default!, default!, default, default, default);
        }
    }

    [Test]
    public async Task A_cleanup_that_uses_up_the_deadline_skips_the_correction_with_uncorrected_timeout()
    {
        _cleaner.CleanAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(_ =>
        {
            _time.Advance(SpeechPostProcessingLimits.Deadline - SpeechPostProcessingLimits.MinCorrection + TimeSpan.FromMilliseconds(1));
            return SpeechStepResult.Failed;
        });

        var refined = await Create().RefineAsync("Frag Quen", German, true, true, CancellationToken.None);

        refined.ShouldBe(new RefinedTranscript(
            "Frag Qwen", null, SpeechCorrectionOutcomes.UncorrectedTimeout,
            SpeechPostProcessingLimits.Deadline - SpeechPostProcessingLimits.MinCorrection + TimeSpan.FromMilliseconds(1)));
        await _corrector.DidNotReceiveWithAnyArgs().CorrectAsync(default!, default!, default!, default, default, default);
    }

    [Test]
    public async Task A_cleanup_that_never_answers_is_cut_off_at_the_deadline_and_the_correction_is_skipped()
    {
        var never = new TaskCompletionSource<SpeechStepResult>();
        _cleaner.CleanAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(never.Task);

        var call = Create().RefineAsync("Frag Quen", German, true, true, CancellationToken.None);
        call.IsCompleted.ShouldBeFalse();
        _time.Advance(SpeechPostProcessingLimits.Deadline);

        var refined = await call.WaitAsync(WaitLimit);
        refined.Text.ShouldBe("Frag Qwen");
        refined.Correction.ShouldBe(SpeechCorrectionOutcomes.UncorrectedTimeout);
        refined.CleanupTime.ShouldBe(SpeechPostProcessingLimits.Deadline);
        await _corrector.DidNotReceiveWithAnyArgs().CorrectAsync(default!, default!, default!, default, default, default);
    }

    [Test]
    public async Task The_total_post_processing_never_exceeds_the_deadline_even_when_the_correction_ignores_its_cancellation()
    {
        var cleanupTime = TimeSpan.FromSeconds(1);
        var left = SpeechPostProcessingLimits.Deadline - cleanupTime;
        _cleaner.CleanAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(_ =>
        {
            _time.Advance(cleanupTime);
            return SpeechStepResult.Failed;
        });
        var never = new TaskCompletionSource<SpeechStepResult>();
        _corrector.CorrectAsync(default!, default!, default!, default, default, default).ReturnsForAnyArgs(never.Task);
        var started = _time.GetUtcNow();

        var call = Create().RefineAsync("Frag Quen", German, true, true, CancellationToken.None);
        _time.Advance(left - TimeSpan.FromMilliseconds(1));
        call.IsCompleted.ShouldBeFalse();
        _time.Advance(TimeSpan.FromMilliseconds(1));

        var refined = await call.WaitAsync(WaitLimit);
        refined.ShouldBe(new RefinedTranscript("Frag Qwen", null, SpeechCorrectionOutcomes.UncorrectedTimeout, cleanupTime, left));
        (_time.GetUtcNow() - started).ShouldBe(SpeechPostProcessingLimits.Deadline);
        await _corrector.Received(1).CorrectAsync("Frag Qwen", German, Arg.Any<IReadOnlyList<string>>(), left, Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_real_cleanup_that_runs_into_the_deadline_is_tallied_and_charged()
    {
        var client = Substitute.For<ILocalCleanupClient>();
        var stepEnded = new List<Task>();
        client.CompleteAsync(default!, default!, default).ReturnsForAnyArgs(call =>
        {
            var wait = Task.Delay(Timeout.InfiniteTimeSpan, call.ArgAt<CancellationToken>(2));
            stepEnded.Add(wait.ContinueWith(_ => { }, TaskScheduler.Default));
            return wait.ContinueWith<SpeechCleanupCompletion>(
                task => throw new OperationCanceledException(call.ArgAt<CancellationToken>(2)), TaskScheduler.Default);
        });
        var tally = new SpeechCleanupSlownessTally();
        var usage = new RecordingUsageMeter();
        var options = TestSpeechTarget.Options(new KcSpeechOptions { CleanupUrl = "http://127.0.0.1:8090/" });
        _cleaner = new SpeechCleaner(options, client, tally, usage, _time, NullLogger<SpeechCleaner>.Instance);

        for (var run = 0; run < SpeechCleanupServiceLimits.SlowThreshold; run++)
        {
            var call = Create().RefineAsync("ähm frag Quen nach dem Stand", German, false, true, CancellationToken.None);
            _time.Advance(SpeechPostProcessingLimits.Deadline);

            (await call.WaitAsync(WaitLimit)).Correction.ShouldBe(SpeechCorrectionOutcomes.UncorrectedTimeout);
            await stepEnded[run].WaitAsync(WaitLimit);
            await WaitUntilAsync(() => usage.Added.Count > run);
        }

        usage.Added.Count.ShouldBe(SpeechCleanupServiceLimits.SlowThreshold);
        await WaitUntilAsync(() => tally.OftenSlow);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var limit = new CancellationTokenSource(WaitLimit);
        while (!condition())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(10), limit.Token);
        }
    }

    private SpeechTranscriptRefiner Create() =>
        new(
            _glossary,
            TestSpeechTarget.Options(new KcSpeechOptions
            {
                BuiltInGlossary =
                [
                    new SpeechGlossaryRule("Qwen", ["Quen"]),
                    new SpeechGlossaryRule("Auditus", ["Distel"]),
                ],
            }),
            _cleaner,
            _corrector,
            Substitute.For<ISpeechPostProcessor>(),
            NullLogger<SpeechTranscriptRefiner>.Instance,
            _time,
            new SharedGlossaryReader(_shared));
}
