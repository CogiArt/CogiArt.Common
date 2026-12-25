// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Synthesis;
using CogiArt.Common.Api.Tests.Testing;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// One sentence goes to the voice at the configured address whenever the local engine applies (stored, or by default without a row;
/// the switch for spoken replies does not matter); with speech switched off nothing is sent. The text is prepared before it is sent
/// (markdown out, the app's filter applied), nothing is sent when nothing speakable is left; the voice that applies is used; a failure
/// of the service passes through as its kind. Every synthesis writes one duration line with numbers and ids only, and a synthesis
/// never asks the service for its models.
/// </summary>
[TestFixture]
public class SpeechSynthesisServiceTests
{
    private const string Address = TestSpeechTarget.LocalAddress;
    private const string Language = "de";
    private const string Voice = "supertonic:M4";
    private const int RetryAfterSeconds = 5;
    private const int SynthesizeMilliseconds = 1234;
    private const string TextMarker = "duration-text-marker-41";

    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);
    private static readonly byte[] Audio = TestWav.Pcm16Mono();

    private FakeSpeechSettingsRepository _repository = null!;
    private ILocalTtsClient _client = null!;
    private SpeechModelInstallStatus _models = null!;
    private LogCapture _logs = null!;
    private ManualTimeProvider _time = null!;
    private SpeechSynthesisService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _client = Substitute.For<ILocalTtsClient>();
        _client.SynthesizeAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechSynthesisResult.Synthesized(Audio));
        _models = ReadyModels.Create();
        _logs = new LogCapture();
        _time = new ManualTimeProvider(Now);
        _service = new SpeechSynthesisService(
            _repository,
            TestSpeechTarget.Create(),
            _client,
            _models,
            new SpokenTextPreparer(new FakeSpokenTextFilter(FakeSpokenTextFilter.LongWithheld)),
            new CapturingLogger<SpeechSynthesisService>(_logs),
            _time);
    }

    [Test]
    public async Task Without_a_stored_row_the_sentence_goes_to_the_configured_service_with_the_default_voice()
    {
        var result = await SynthesizeAsync("Hallo Welt.");

        result.Wav.ShouldBe(Audio);
        await _client.Received(1).SynthesizeAsync(Address, "Hallo Welt.", SpeechVoiceIds.Default, Language, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task With_speech_off_nothing_is_configured_and_nothing_is_sent()
    {
        Store(SpeechEngine.None);

        var result = await SynthesizeAsync("Hallo Welt.");

        result.Failure.ShouldBe(SpeechFailureKind.NotConfigured);
        await _client.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default!, default!, default!, default);
    }

    [Test]
    public async Task A_text_that_grows_far_beyond_the_limit_once_it_is_prepared_is_refused_as_too_long_and_nothing_is_sent()
    {
        Store(SpeechEngine.LocalStt);

        var result = await SynthesizeAsync(FakeSpokenTextFilter.TextThatGrowsBeyondTheLimit);

        result.TextTooLong.ShouldBeTrue();
        result.Failure.ShouldBeNull();
        result.Wav.ShouldBeNull();
        await _client.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default!, default!, default!, default);
    }

    [Test]
    public async Task The_stored_voice_and_the_language_are_used()
    {
        Store(SpeechEngine.LocalStt);

        var result = await SynthesizeAsync("Hallo Welt.");

        result.Wav.ShouldBe(Audio);
        await _client.Received(1).SynthesizeAsync(Address, "Hallo Welt.", Voice, Language, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task The_switch_for_spoken_replies_does_not_matter()
    {
        Store(SpeechEngine.LocalStt);
        _repository.Stored!.SpokenReplies = false;

        var result = await SynthesizeAsync("Hallo Welt.");

        result.Wav.ShouldBe(Audio);
    }

    [Test]
    public async Task The_text_is_prepared_before_it_is_sent()
    {
        Store(SpeechEngine.LocalStt);

        await SynthesizeAsync("**Wichtig:** NAME-0001 schrieb [hier](https://example.com/x).");

        await _client.Received(1).SynthesizeAsync(
            Address, $"Wichtig: {FakeSpokenTextFilter.LongWithheld} schrieb hier.", Voice, Language, Arg.Any<CancellationToken>());
    }

    [TestCase("---")]
    [TestCase("```")]
    [TestCase("|---|---|")]
    public async Task Only_markup_is_nothing_to_speak_and_nothing_is_sent(string text)
    {
        Store(SpeechEngine.LocalStt);

        var result = await SynthesizeAsync(text);

        result.Wav.ShouldBeNull();
        result.Failure.ShouldBeNull();
        await _client.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default!, default!, default!, default);
    }

    [Test]
    public async Task A_failure_of_the_service_passes_through_with_its_retry_after()
    {
        Store(SpeechEngine.LocalStt);
        _client.SynthesizeAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechSynthesisResult.Failed(SpeechFailureKind.Busy, RetryAfterSeconds));

        var result = await SynthesizeAsync("Hallo Welt.");

        result.Failure.ShouldBe(SpeechFailureKind.Busy);
        result.RetryAfterSeconds.ShouldBe(RetryAfterSeconds);
    }

    [TestCase(SpeechModelInstallState.Installing, SpeechFailureKind.ModelsInstalling)]
    [TestCase(SpeechModelInstallState.FailedWillRetry, SpeechFailureKind.ModelsInstallRetrying)]
    public async Task A_missing_voice_while_the_models_are_installed_says_so(SpeechModelInstallState state, SpeechFailureKind expected)
    {
        Store(SpeechEngine.LocalStt);
        _models.NoneYet(state);
        _client.SynthesizeAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechSynthesisResult.Failed(SpeechFailureKind.VoiceNotInstalled));

        (await SynthesizeAsync("Hallo Welt.")).Failure.ShouldBe(expected);
    }

    [Test]
    public async Task A_missing_voice_once_the_models_are_ready_stays_voice_not_installed()
    {
        Store(SpeechEngine.LocalStt);
        _client.SynthesizeAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechSynthesisResult.Failed(SpeechFailureKind.VoiceNotInstalled));

        (await SynthesizeAsync("Hallo Welt.")).Failure.ShouldBe(SpeechFailureKind.VoiceNotInstalled);
    }

    [Test]
    public void The_result_never_prints_the_audio()
    {
        SpeechSynthesisResult.Synthesized(Audio).ToString().ShouldNotContain("RIFF");
    }

    [Test]
    public async Task Every_synthesis_logs_one_duration_line_with_numbers_and_ids_only()
    {
        Store(SpeechEngine.LocalStt);
        _client.SynthesizeAsync(default!, default!, default!, default!, default).ReturnsForAnyArgs(_ =>
        {
            _time.Advance(TimeSpan.FromMilliseconds(SynthesizeMilliseconds));
            return SpeechSynthesisResult.Synthesized(Audio);
        });
        var spoken = $"{TextMarker} bleibt hier.";

        await SynthesizeAsync(spoken);
        await SynthesizeAsync("---");
        await SynthesizeAsync(FakeSpokenTextFilter.TextThatGrowsBeyondTheLimit);
        _client.SynthesizeAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechSynthesisResult.Failed(SpeechFailureKind.Busy, RetryAfterSeconds));
        await SynthesizeAsync(spoken);

        var lines = _logs.Entries.Where(entry => entry.Template == SpeechSynthesisDurationLog.Message).Select(entry => entry.Message).ToList();
        var audioSeconds = WavHeaderRule.DurationSeconds(Audio).ToString("0.0", CultureInfo.InvariantCulture);
        lines.ShouldBe(
        [
            $"Speech synthesis: {SynthesizeMilliseconds} ms, prepared {spoken.Length} chars, audio {audioSeconds} s, outcome ok, voice {Voice}, model {SpeechModelIds.Voice}",
            $"Speech synthesis: 0 ms, prepared 0 chars, audio 0.0 s, outcome nothing, voice {Voice}, model {SpeechModelIds.Voice}",
            $"Speech synthesis: 0 ms, prepared {FakeSpokenTextFilter.GrownLength} chars, audio 0.0 s, outcome too-long, voice {Voice}, model {SpeechModelIds.Voice}",
            $"Speech synthesis: 0 ms, prepared {spoken.Length} chars, audio 0.0 s, outcome Busy, voice {Voice}, model {SpeechModelIds.Voice}",
        ]);
        string.Join("\n", _logs.AllText).ShouldNotContain(TextMarker);
        string.Join("\n", _logs.AllText).ShouldNotContain("127.0.0.1");
    }

    [Test]
    public async Task A_synthesis_never_refreshes_the_inventory()
    {
        var modelsClient = Substitute.For<ILocalSpeechModelsClient>();
        _ = new SpeechModelInventory(modelsClient, TestSpeechTarget.Create(), _models, new SpeechModelInstallTrigger(), _time);
        Store(SpeechEngine.LocalStt);

        await SynthesizeAsync("Hallo Welt.");
        _client.SynthesizeAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechSynthesisResult.Failed(SpeechFailureKind.VoiceNotInstalled));
        await SynthesizeAsync("Hallo Welt.");

        await modelsClient.DidNotReceiveWithAnyArgs().ListInstalledAsync(default!, default);
        await _client.DidNotReceiveWithAnyArgs().CheckVoiceInstalledAsync(default!, default);
        typeof(SpeechSynthesisService).GetConstructors().Single().GetParameters()
            .ShouldNotContain(parameter => parameter.ParameterType == typeof(SpeechModelInventory));
    }

    private Task<SpeechSynthesisResult> SynthesizeAsync(string text) =>
        _service.SynthesizeAsync(text, Language, CancellationToken.None);

    private void Store(SpeechEngine engine) =>
        _repository.Stored = new SpeechSetting { Id = 1, Engine = engine, SpokenReplies = true, ReplyVoice = Voice };
}
