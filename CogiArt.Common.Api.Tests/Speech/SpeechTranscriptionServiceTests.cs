// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Shared;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.Core.Usage;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Speech.Cleanup;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.Speech.PostProcess;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Transcription;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// A transcription goes to the configured address whenever the local engine applies (stored, or by default without a row); with
/// speech switched off the service is never called; the text that comes back is cleaned of control and bidirectional characters,
/// on one line, and cut to the limit; every failure of the service passes through as its kind.
/// </summary>
[TestFixture]
public class SpeechTranscriptionServiceTests
{
    private const string Address = TestSpeechTarget.LocalAddress;
    private const string Language = "de";
    private const string Heard = "Guten Morgen";
    private const int RetryAfterSeconds = 5;

    private FakeSpeechSettingsRepository _repository = null!;
    private ILocalSttClient _client = null!;
    private ICloudSttClient _cloudClient = null!;
    private ISpeechTranscriptRefiner _refiner = null!;
    private SpeechTranscriptionService _handler = null!;
    private SpeechModelInstallStatus _models = null!;
    private byte[] _wav = null!;
    private LogCapture _logs = null!;
    private ManualTimeProvider _time = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _logs = new LogCapture();
        _time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        _client = Substitute.For<ILocalSttClient>();
        _client.TranscribeAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechTranscriptionResult.Transcribed(Heard));
        _models = ReadyModels.Create();
        _refiner = Substitute.For<ISpeechTranscriptRefiner>();
        _refiner.RefineAsync(default!, default!, default, default, default)
            .ReturnsForAnyArgs(call => Task.FromResult(new RefinedTranscript(call.ArgAt<string>(0), null, SpeechCorrectionOutcomes.Skipped)));
        _cloudClient = Substitute.For<ICloudSttClient>();
        _handler = Handler(new CloudSpeechProviders(new FakeCloudSpeechProviderSource(CloudSpeechModels.GroqProviderId)));
        _wav = TestWav.Pcm16Mono();
    }

    [Test]
    public async Task Without_a_stored_row_the_configured_service_is_called_with_the_audio_and_the_language()
    {
        var result = await TranscribeAsync();

        result.Text.ShouldBe(Heard);
        result.Failure.ShouldBeNull();
        await _client.Received(1).TranscribeAsync(Address, _wav, Language, SpeechModelIds.Recognition, Arg.Any<CancellationToken>());
    }

    [TestCase(null)]
    [TestCase(SpeechFailureKind.CloudFailed)]
    public async Task A_cloud_model_gets_the_recording_alone_and_its_failure_never_falls_back_to_the_local_service(SpeechFailureKind? failure)
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.CloudGroq };
        _cloudClient.TranscribeAsync(default!, default!, default!, default!, default).ReturnsForAnyArgs(
            failure is { } kind ? SpeechTranscriptionResult.Failed(kind) : SpeechTranscriptionResult.Transcribed(Heard));

        var result = await TranscribeAsync();

        result.Failure.ShouldBe(failure);
        result.Text.ShouldBe(failure is null ? Heard : null);
        await _cloudClient.Received(1).TranscribeAsync(
            CloudSpeechModels.GroqProviderId,
            CloudSpeechModels.Find(SpeechModelIds.CloudGroq)!, _wav, Language, Arg.Any<CancellationToken>());
        await _client.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default!, default!, default!, default);
    }

    [Test]
    public async Task A_cloud_model_without_a_key_sends_nothing_and_a_local_model_never_reaches_the_cloud()
    {
        _handler = Handler(new CloudSpeechProviders(new NoCloudSpeechProviders()));
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.CloudGroq };
        (await TranscribeAsync()).Failure.ShouldBe(SpeechFailureKind.CloudKeyMissing);
        await _client.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default!, default!, default!, default);

        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt };
        _client.TranscribeAsync(default!, default!, default!, default!, default).ReturnsForAnyArgs(SpeechTranscriptionResult.Failed(SpeechFailureKind.Unreachable));
        (await TranscribeAsync()).Failure.ShouldBe(SpeechFailureKind.Unreachable);
        await _cloudClient.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default!, default!, default!, default);
    }

    [TestCase(SpeechModelIds.Recognition)]
    [TestCase(SpeechModelIds.Ribbon)]
    public async Task A_local_model_whose_service_does_not_answer_never_switches_to_a_usable_cloud_model(string localModel)
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = localModel };
        _client.TranscribeAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechTranscriptionResult.Failed(SpeechFailureKind.Unreachable));

        var result = await TranscribeAsync();

        result.Failure.ShouldBe(SpeechFailureKind.Unreachable);
        result.Text.ShouldBeNull();
        await _client.ReceivedWithAnyArgs(1).TranscribeAsync(default!, default!, default!, default!, default);
        await _cloudClient.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default!, default!, default!, default);
        _repository.Stored!.RecognitionModel.ShouldBe(localModel);
    }

    [Test]
    public async Task A_caller_that_allows_only_the_configured_service_is_refused_with_a_cloud_model_and_nothing_is_sent()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.CloudGroq };

        var result = await _handler.TranscribeAsync(_wav, Language, false, true, CancellationToken.None);

        result.Failure.ShouldBe(SpeechFailureKind.LocalOnly);
        result.Text.ShouldBeNull();
        await _cloudClient.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default!, default!, default!, default);
        await _client.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default!, default!, default!, default);
    }

    [Test]
    public async Task A_caller_that_allows_only_the_configured_service_gets_its_text_with_a_local_model()
    {
        (await _handler.TranscribeAsync(_wav, Language, false, true, CancellationToken.None)).Text.ShouldBe(Heard);

        await _client.Received(1).TranscribeAsync(Address, _wav, Language, SpeechModelIds.Recognition, Arg.Any<CancellationToken>());
    }

    private SpeechTranscriptionService Handler(CloudSpeechProviders providers) =>
        new(_repository, TestSpeechTarget.Create(), _client, providers, _cloudClient, _models, _refiner,
            new CapturingLogger<SpeechTranscriptionService>(_logs), _time);

    [TestCase(true, SpeechModelIds.Ribbon)]
    [TestCase(false, SpeechModelIds.Recognition)]
    public async Task The_chosen_model_is_used_once_it_is_installed_and_parakeet_until_then(bool installed, string expected)
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.Ribbon };
        if (installed)
        {
            _models.SetInstalled(new HashSet<string>(StringComparer.Ordinal) { SpeechModelIds.Ribbon });
        }

        (await TranscribeAsync()).Text.ShouldBe(Heard);

        await _client.Received(1).TranscribeAsync(Address, _wav, Language, expected, Arg.Any<CancellationToken>());
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task The_cleaned_text_goes_through_the_refiner_with_the_wish_of_the_caller_and_its_answer_is_cleaned_again(bool correct)
    {
        _refiner.RefineAsync(Heard, Language, correct, false, Arg.Any<CancellationToken>()).Returns(new RefinedTranscript("Auditus‮heard\nagain", null, SpeechCorrectionOutcomes.Skipped));

        var result = await _handler.TranscribeAsync(_wav, Language, correct, false, CancellationToken.None);

        result.Text.ShouldBe("Auditusheard again");
        await _refiner.Received(1).RefineAsync(Heard, Language, correct, false, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task With_the_ai_correction_switched_off_the_refiner_is_never_asked_to_correct()
    {
        _repository.Stored = new SpeechSetting { Id = 1, Engine = SpeechEngine.LocalStt, AiCorrection = false };

        await _handler.TranscribeAsync(_wav, Language, true, false, CancellationToken.None);

        await _refiner.Received(1).RefineAsync(Heard, Language, false, false, Arg.Any<CancellationToken>());
    }

    [TestCase(true, true)]
    [TestCase(false, false)]
    public async Task The_cleanup_is_asked_only_by_the_assistant_bar_while_the_owner_switched_it_on(bool correct, bool asked)
    {
        _repository.Stored = new SpeechSetting { Id = 1, Engine = SpeechEngine.LocalStt, AiCorrection = false, Cleanup = true };

        await _handler.TranscribeAsync(_wav, Language, correct, false, CancellationToken.None);

        await _refiner.Received(1).RefineAsync(Heard, Language, false, asked, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Without_a_stored_choice_the_cleanup_is_off()
    {
        await _handler.TranscribeAsync(_wav, Language, true, false, CancellationToken.None);

        await _refiner.Received(1).RefineAsync(Heard, Language, true, false, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task The_text_before_the_cleanup_is_answered_cleaned_like_the_text()
    {
        _refiner.RefineAsync(default!, default!, default, default, default)
            .ReturnsForAnyArgs(new RefinedTranscript("Guten Morgen.", "äh guten\u0007 morgen", SpeechCorrectionOutcomes.Corrected));

        var result = await _handler.TranscribeAsync(_wav, Language, true, false, CancellationToken.None);

        result.Text.ShouldBe("Guten Morgen.");
        result.BeforeCleanup.ShouldBe("äh guten morgen");
    }

    [Test]
    public async Task A_text_before_the_cleanup_that_is_equal_after_cleaning_is_not_answered()
    {
        _refiner.RefineAsync(default!, default!, default, default, default)
            .ReturnsForAnyArgs(new RefinedTranscript("Guten Morgen", "Guten\u0007 Morgen", SpeechCorrectionOutcomes.Corrected));

        (await _handler.TranscribeAsync(_wav, Language, true, false, CancellationToken.None)).BeforeCleanup.ShouldBeNull();
    }

    [Test]
    public async Task A_failure_of_the_service_never_reaches_the_refiner()
    {
        _client.TranscribeAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechTranscriptionResult.Failed(SpeechFailureKind.Unreachable));

        await TranscribeAsync();

        await _refiner.DidNotReceiveWithAnyArgs().RefineAsync(default!, default!, default, default, default);
    }

    [Test]
    public async Task With_the_engine_off_nothing_is_configured_and_the_service_is_never_called()
    {
        Store(SpeechEngine.None);

        var result = await TranscribeAsync();

        result.Failure.ShouldBe(SpeechFailureKind.NotConfigured);
        result.Text.ShouldBeNull();
        await _client.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default!, default!, default!, default);
    }

    [Test]
    public async Task The_text_is_cleaned_of_control_and_bidirectional_characters_and_kept_on_one_line()
    {
        _client.TranscribeAsync(default!, default!, default!, default!, default).ReturnsForAnyArgs(
            SpeechTranscriptionResult.Transcribed("  Guten\u0000 Morgen\r\nzusammen‮ ​gut\u0007  "));
        Store(SpeechEngine.LocalStt);

        var result = await TranscribeAsync();

        result.Text.ShouldBe("Guten Morgen zusammen gut");
    }

    [Test]
    public async Task A_cyrillic_answer_to_german_speech_reaches_the_field_in_latin_letters()
    {
        _client.TranscribeAsync(default!, default!, default!, default!, default).ReturnsForAnyArgs(SpeechTranscriptionResult.Transcribed("Я."));
        Store(SpeechEngine.LocalStt);

        var result = await TranscribeAsync();

        result.Text.ShouldBe("Ja.");
    }

    [Test]
    public async Task An_empty_text_is_a_success()
    {
        _client.TranscribeAsync(default!, default!, default!, default!, default).ReturnsForAnyArgs(SpeechTranscriptionResult.Transcribed(string.Empty));
        Store(SpeechEngine.LocalStt);

        var result = await TranscribeAsync();

        result.Failure.ShouldBeNull();
        result.Text.ShouldBe(string.Empty);
    }

    [Test]
    public async Task A_text_over_the_limit_is_cut_without_splitting_a_surrogate_pair()
    {
        var text = new string('a', SpeechRules.MaxTextLength - 1) + "\U0001F600" + new string('b', SpeechRules.MaxTextLength);
        _client.TranscribeAsync(default!, default!, default!, default!, default).ReturnsForAnyArgs(SpeechTranscriptionResult.Transcribed(text));
        Store(SpeechEngine.LocalStt);

        var result = await TranscribeAsync();

        result.Text!.Length.ShouldBeLessThanOrEqualTo(SpeechRules.MaxTextLength);
        result.Text.ShouldBe(new string('a', SpeechRules.MaxTextLength - 1));
    }

    [Test]
    public async Task A_text_of_exactly_the_limit_is_kept_whole()
    {
        var text = new string('x', SpeechRules.MaxTextLength);
        _client.TranscribeAsync(default!, default!, default!, default!, default).ReturnsForAnyArgs(SpeechTranscriptionResult.Transcribed(text));
        Store(SpeechEngine.LocalStt);

        (await TranscribeAsync()).Text.ShouldBe(text);
    }

    [TestCase(SpeechFailureKind.Unreachable)]
    [TestCase(SpeechFailureKind.Refused)]
    [TestCase(SpeechFailureKind.BadAnswer)]
    public async Task A_failure_of_the_service_passes_through_as_its_kind(SpeechFailureKind kind)
    {
        _client.TranscribeAsync(default!, default!, default!, default!, default).ReturnsForAnyArgs(SpeechTranscriptionResult.Failed(kind));
        Store(SpeechEngine.LocalStt);

        var result = await TranscribeAsync();

        result.Failure.ShouldBe(kind);
        result.Text.ShouldBeNull();
    }

    [Test]
    public async Task A_busy_service_passes_through_with_its_retry_after()
    {
        _client.TranscribeAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechTranscriptionResult.Failed(SpeechFailureKind.Busy, RetryAfterSeconds));
        Store(SpeechEngine.LocalStt);

        var result = await TranscribeAsync();

        result.Failure.ShouldBe(SpeechFailureKind.Busy);
        result.RetryAfterSeconds.ShouldBe(RetryAfterSeconds);
    }

    [TestCase(SpeechModelInstallState.Installing, SpeechFailureKind.ModelsInstalling)]
    [TestCase(SpeechModelInstallState.FailedWillRetry, SpeechFailureKind.ModelsInstallRetrying)]
    public async Task A_refusal_while_the_models_are_installed_says_so(SpeechModelInstallState state, SpeechFailureKind expected)
    {
        _models.NoneYet(state);
        _client.TranscribeAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechTranscriptionResult.Failed(SpeechFailureKind.Refused));
        Store(SpeechEngine.LocalStt);

        (await TranscribeAsync()).Failure.ShouldBe(expected);
    }

    [Test]
    public async Task No_answer_stays_unreachable_while_the_models_are_installed()
    {
        _models.Set(SpeechModelInstallState.Installing);
        _client.TranscribeAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechTranscriptionResult.Failed(SpeechFailureKind.Unreachable));
        Store(SpeechEngine.LocalStt);

        (await TranscribeAsync()).Failure.ShouldBe(SpeechFailureKind.Unreachable);
    }

    [Test]
    public async Task The_microphone_test_without_correct_answers_skipped_and_asks_no_model()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, AiCorrection = true, Cleanup = true };

        var result = await TranscribeAsync();

        result.Correction.ShouldBe(SpeechCorrectionOutcomes.Skipped);
        await _refiner.Received(1).RefineAsync(Heard, Language, false, false, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task The_correction_outcome_of_the_refiner_is_answered()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, AiCorrection = true };
        _refiner.RefineAsync(default!, default!, default, default, default)
            .ReturnsForAnyArgs(new RefinedTranscript(Heard, null, SpeechCorrectionOutcomes.UncorrectedTimeout));

        (await _handler.TranscribeAsync(_wav, Language, true, false, CancellationToken.None)).Correction.ShouldBe(SpeechCorrectionOutcomes.UncorrectedTimeout);
    }

    [Test]
    public async Task Every_transcription_logs_one_duration_line_with_numbers_and_ids_only()
    {
        const string Term = "Glossary-Term-4c1d";
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, AiCorrection = true };
        _client.TranscribeAsync(default!, default!, default!, default!, default).ReturnsForAnyArgs(async _ =>
        {
            _time.Advance(TimeSpan.FromMilliseconds(1234));
            await Task.Yield();
            return SpeechTranscriptionResult.Transcribed(Heard);
        });
        _refiner.RefineAsync(default!, default!, default, default, default).ReturnsForAnyArgs(new RefinedTranscript(
            Heard + " " + Term, null, SpeechCorrectionOutcomes.Corrected, TimeSpan.Zero, TimeSpan.FromMilliseconds(250), "correction-model-1"));

        await _handler.TranscribeAsync(_wav, Language, true, false, CancellationToken.None);
        _client.TranscribeAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechTranscriptionResult.Failed(SpeechFailureKind.Unreachable));
        await _handler.TranscribeAsync(_wav, Language, true, false, CancellationToken.None);

        var lines = _logs.Entries.Where(entry => entry.Template == SpeechDurationLog.Message).Select(entry => entry.Message).ToList();
        lines.Count.ShouldBe(2);
        lines[0].ShouldBe(
            $"Speech transcription: 1234 ms, cleanup 0 ms, correction 250 ms, audio {Seconds()} s, outcome ok, correction corrected, "
            + $"model {SpeechModelIds.Recognition}, correction model correction-model-1");
        lines[1].ShouldBe(
            $"Speech transcription: 0 ms, cleanup 0 ms, correction 0 ms, audio {Seconds()} s, outcome Unreachable, correction -, "
            + $"model {SpeechModelIds.Recognition}, correction model -");
        foreach (var text in _logs.AllText)
        {
            text.ShouldNotContain(Heard);
            text.ShouldNotContain(Term);
        }
    }

    [Test]
    public async Task A_correction_model_that_ignores_its_cancellation_and_is_cut_at_the_deadline_is_named_in_the_duration_line()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, AiCorrection = true };
        var model = new FakeCorrectionModel((_, _) => new TaskCompletionSource<SpeechCorrectionAnswer>().Task);
        var resolver = Substitute.For<ISpeechCorrectionModelResolver>();
        resolver.ResolveAsync(default).ReturnsForAnyArgs(Task.FromResult<ISpeechCorrectionModel?>(model));
        var corrector = new SpeechAiCorrector(
            resolver, new NoSpeechGlossaryNames(), new UnlimitedLlmUsageMeter(), _time, NullLogger<SpeechAiCorrector>.Instance);
        var cleaner = Substitute.For<ISpeechCleaner>();
        cleaner.CleanAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(SpeechStepResult.Skipped);
        _refiner = new SpeechTranscriptRefiner(
            new FakeSpeechGlossaryRepository(), TestSpeechTarget.Options(new KcSpeechOptions()), cleaner, corrector,
            Substitute.For<ISpeechPostProcessor>(), NullLogger<SpeechTranscriptRefiner>.Instance, _time,
            new SharedGlossaryReader(new NoAppLinkSharedContent()));
        _handler = Handler(new CloudSpeechProviders(new NoCloudSpeechProviders()));

        var call = _handler.TranscribeAsync(_wav, Language, true, false, CancellationToken.None);
        call.IsCompleted.ShouldBeFalse();
        _time.Advance(SpeechPostProcessingLimits.Deadline);
        await call.WaitAsync(TimeSpan.FromSeconds(30));

        model.Requests.Count.ShouldBe(1);
        _logs.Entries.Where(entry => entry.Template == SpeechDurationLog.Message).Select(entry => entry.Message).ShouldHaveSingleItem()
            .ShouldEndWith(
                $"outcome ok, correction {SpeechCorrectionOutcomes.UncorrectedTimeout}, model {SpeechModelIds.Recognition}, "
                + $"correction model {FakeCorrectionModel.Id}");
    }

    private string Seconds() =>
        WavHeaderRule.DurationSeconds(_wav).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

    private Task<SpeechTranscriptionResult> TranscribeAsync() =>
        _handler.TranscribeAsync(_wav, Language, false, false, CancellationToken.None);

    private void Store(SpeechEngine engine) =>
        _repository.Stored = new SpeechSetting { Id = 1, Engine = engine };
}
