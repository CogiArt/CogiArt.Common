// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Shared;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Speech.Cleanup;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.Speech.PostProcess;
using CogiArt.Common.Api.Speech.Transcription;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// With <see cref="SpeechPostProcessingMode.Merged"/> the refiner asks the merged post-processing once, with the whole shared deadline,
/// in place of the local cleanup and the AI correction (neither is asked); the caller's correction wish starts it, the cleanup wish alone
/// does not. A changed text is the result with the text of the name list as the text before it; without a model the text of the name
/// list stays (no smoothing, no correction); a step that ignores its limit is cut off at the deadline and named. With the default mode
/// the merged post-processing is never asked.
/// </summary>
[TestFixture]
public class SpeechTranscriptRefinerMergedTests
{
    private const string German = "de";
    private const string Model = "post-model-1";

    private ISpeechAiCorrector _corrector = null!;
    private ISpeechCleaner _cleaner = null!;
    private ISpeechPostProcessor _postProcessor = null!;
    private ManualTimeProvider _time = null!;

    [SetUp]
    public void SetUp()
    {
        _time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        _corrector = Substitute.For<ISpeechAiCorrector>();
        _cleaner = Substitute.For<ISpeechCleaner>();
        _postProcessor = Substitute.For<ISpeechPostProcessor>();
        _postProcessor.PostProcessAsync(default!, default!, default!, default, default, default).ReturnsForAnyArgs(SpeechStepResult.Skipped);
    }

    [Test]
    public async Task The_merged_step_gets_the_text_of_the_name_list_the_terms_and_the_whole_deadline()
    {
        _postProcessor.PostProcessAsync("Frag ähm Qwen", German, Arg.Any<IReadOnlyList<string>>(), Arg.Any<TimeSpan>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
            .Returns(new SpeechStepResult("Frag Qwen.", SpeechStepOutcome.Changed, Model));

        var refined = await Create(SpeechPostProcessingMode.Merged).RefineAsync("Frag ähm Quen", German, true, true, CancellationToken.None);

        refined.Text.ShouldBe("Frag Qwen.");
        refined.BeforeCleanup.ShouldBe("Frag ähm Qwen");
        refined.Correction.ShouldBe(SpeechCorrectionOutcomes.Corrected);
        refined.CorrectionModelId.ShouldBe(Model);
        refined.CleanupTime.ShouldBe(TimeSpan.Zero);
        await _postProcessor.Received(1).PostProcessAsync(
            "Frag ähm Qwen", German, Arg.Is<IReadOnlyList<string>>(terms => terms.Contains("Qwen")), SpeechPostProcessingLimits.Deadline,
            Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>());
        await _cleaner.DidNotReceiveWithAnyArgs().CleanAsync(default!, default!, default!, default, default);
        await _corrector.DidNotReceiveWithAnyArgs().CorrectAsync(default!, default!, default!, default, default, default);
    }

    [Test]
    public async Task Without_a_model_the_text_of_the_name_list_stays_and_nothing_else_runs()
    {
        var refined = await Create(SpeechPostProcessingMode.Merged).RefineAsync("Frag ähm Quen", German, true, true, CancellationToken.None);

        refined.ShouldBe(new RefinedTranscript("Frag ähm Qwen", null, SpeechCorrectionOutcomes.Skipped));
        await _cleaner.DidNotReceiveWithAnyArgs().CleanAsync(default!, default!, default!, default, default);
        await _corrector.DidNotReceiveWithAnyArgs().CorrectAsync(default!, default!, default!, default, default, default);
    }

    [Test]
    public async Task An_unchanged_answer_counts_as_corrected_without_a_text_before()
    {
        _postProcessor.PostProcessAsync(default!, default!, default!, default, default, default)
            .ReturnsForAnyArgs(new SpeechStepResult(null, SpeechStepOutcome.Unchanged, Model));

        (await Create(SpeechPostProcessingMode.Merged).RefineAsync("Frag Quen", German, true, false, CancellationToken.None))
            .ShouldBe(new RefinedTranscript("Frag Qwen", null, SpeechCorrectionOutcomes.Corrected, CorrectionModelId: Model));
    }

    [Test]
    public async Task The_cleanup_wish_alone_does_not_start_the_merged_step()
    {
        (await Create(SpeechPostProcessingMode.Merged).RefineAsync("Frag Quen", German, false, true, CancellationToken.None))
            .ShouldBe(new RefinedTranscript("Frag Qwen", null, SpeechCorrectionOutcomes.Skipped));

        await _postProcessor.DidNotReceiveWithAnyArgs().PostProcessAsync(default!, default!, default!, default, default, default);
        await _cleaner.DidNotReceiveWithAnyArgs().CleanAsync(default!, default!, default!, default, default);
    }

    [Test]
    public async Task A_merged_step_that_ignores_its_limit_is_cut_at_the_deadline_and_named()
    {
        _postProcessor.PostProcessAsync(default!, default!, default!, default, default, default)
            .ReturnsForAnyArgs(call =>
            {
                call.Arg<Action<string>?>()?.Invoke(Model);
                return new TaskCompletionSource<SpeechStepResult>().Task;
            });

        var running = Create(SpeechPostProcessingMode.Merged).RefineAsync("Frag Quen", German, true, false, CancellationToken.None);
        running.IsCompleted.ShouldBeFalse();
        _time.Advance(SpeechPostProcessingLimits.Deadline);

        var refined = await running.WaitAsync(TimeSpan.FromSeconds(30));
        refined.Text.ShouldBe("Frag Qwen");
        refined.Correction.ShouldBe(SpeechCorrectionOutcomes.UncorrectedTimeout);
        refined.CorrectionModelId.ShouldBe(Model);
    }

    [Test]
    public async Task With_the_default_mode_the_merged_step_is_never_asked()
    {
        _cleaner.CleanAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(SpeechStepResult.Skipped);
        _corrector.CorrectAsync(default!, default!, default!, default, default, default).ReturnsForAnyArgs(SpeechStepResult.Skipped);

        await Create(SpeechPostProcessingMode.Separate).RefineAsync("Frag Quen", German, true, true, CancellationToken.None);

        await _postProcessor.DidNotReceiveWithAnyArgs().PostProcessAsync(default!, default!, default!, default, default, default);
        await _cleaner.ReceivedWithAnyArgs(1).CleanAsync(default!, default!, default!, default, default);
        new KcSpeechOptions().PostProcessing.ShouldBe(SpeechPostProcessingMode.Separate);
    }

    private SpeechTranscriptRefiner Create(SpeechPostProcessingMode mode) =>
        new(
            new FakeSpeechGlossaryRepository(),
            TestSpeechTarget.Options(new KcSpeechOptions
            {
                BuiltInGlossary = [new SpeechGlossaryRule("Qwen", ["Quen"])],
                PostProcessing = mode,
            }),
            _cleaner,
            _corrector,
            _postProcessor,
            NullLogger<SpeechTranscriptRefiner>.Instance,
            _time,
            new SharedGlossaryReader(new NoAppLinkSharedContent()));
}
