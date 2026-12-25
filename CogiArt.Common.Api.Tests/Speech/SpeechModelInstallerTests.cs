// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// One pass of the automatic installation of the speech models (the reference app's tests ported, plus the library's options): missing
/// models are installed in order (the chosen recognition model, the voice, the app's extra ids) at the configured address; listed ones
/// are never posted; a service that does not list its models or does not answer an installation ends the pass as failed, to be tried
/// again (a refused model does not stop the next one); a model the service is installing right now is no failure; with speech switched
/// off or without a local speech service nothing is asked. The state follows each outcome, and every installation call writes one
/// duration line with the model id and the outcome, never the address.
/// </summary>
[TestFixture]
public class SpeechModelInstallerTests
{
    private const string ApiKey = "client-key-31aa";
    private const string InstallKey = "admin-key-77bc";

    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private FakeSpeechSettingsRepository _repository = null!;
    private ILocalSpeechModelsClient _client = null!;
    private SpeechModelInstallStatus _status = null!;
    private ManualTimeProvider _time = null!;
    private LogCapture _logs = null!;
    private KcSpeechOptions _speech = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _client = Substitute.For<ILocalSpeechModelsClient>();
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(SpeechModelInstallOutcome.Installed);
        _status = new SpeechModelInstallStatus();
        _time = new ManualTimeProvider(Now);
        _logs = new LogCapture();
        _speech = new KcSpeechOptions { LocalSttUrl = TestSpeechTarget.LocalAddress, ApiKey = ApiKey, InstallKey = InstallKey, AutoInstallModels = true };
    }

    [Test]
    public async Task Missing_models_are_installed_in_order_and_the_state_is_ready()
    {
        Listed();

        var state = await Installer().RunOnceAsync(CancellationToken.None);

        state.ShouldBe(SpeechModelInstallState.Ready);
        _status.Current.ShouldBe(SpeechModelInstallState.Ready);
        Received.InOrder(() =>
        {
            _client.InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Recognition, Arg.Any<CancellationToken>());
            _client.InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Voice, Arg.Any<CancellationToken>());
        });
        _status.StateOf(SpeechModelIds.Recognition).ShouldBe(SpeechModelInstallState.Ready);
        string.Join(Environment.NewLine, _logs.AllText).ShouldNotContain(TestSpeechTarget.LocalAddress);
    }

    [Test]
    public async Task Only_the_missing_model_is_installed()
    {
        Listed(SpeechModelIds.Recognition);

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.Ready);

        await _client.Received(1).InstallAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _client.Received(1).InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Voice, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Installed_models_are_never_posted()
    {
        Listed(SpeechModelIds.Recognition, SpeechModelIds.Voice);

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.Ready);

        await _client.DidNotReceiveWithAnyArgs().InstallAsync(default!, default!, default);
        _logs.Messages.ShouldBeEmpty();
    }

    [Test]
    public async Task A_service_that_does_not_list_its_models_fails_the_pass_without_installing()
    {
        _client.ListInstalledAsync(default!, default).ReturnsForAnyArgs((IReadOnlySet<string>?)null);

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.FailedWillRetry);

        _status.Current.ShouldBe(SpeechModelInstallState.FailedWillRetry);
        await _client.DidNotReceiveWithAnyArgs().InstallAsync(default!, default!, default);
    }

    [TestCase(SpeechModelInstallOutcome.ServiceError, 2)]
    [TestCase(SpeechModelInstallOutcome.Unreachable, 1)]
    public async Task A_service_error_or_no_answer_ends_the_pass_as_failed_to_be_tried_again(SpeechModelInstallOutcome outcome, int calls)
    {
        Listed();
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(outcome);

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.FailedWillRetry);

        _status.Current.ShouldBe(SpeechModelInstallState.FailedWillRetry);
        await _client.Received(calls).InstallAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        _logs.Messages.ShouldContain(message => message.Contains(SpeechModelIds.Recognition) && message.Contains(outcome.ToString()));
    }

    [TestCase(SpeechModelInstallOutcome.Refused)]
    [TestCase(SpeechModelInstallOutcome.UnknownModel)]
    public async Task A_refusal_of_the_service_ends_the_pass_as_refused_without_retrying(SpeechModelInstallOutcome outcome)
    {
        Listed();
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(outcome);

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.Refused);

        _status.Current.ShouldBe(SpeechModelInstallState.Refused);
        await _client.Received(2).InstallAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        _status.StateOf(SpeechModelIds.Recognition).ShouldBe(SpeechModelInstallState.Refused);
        _status.Explain(SpeechFailureKind.VoiceNotInstalled, SpeechModelIds.Voice).ShouldBe(SpeechFailureKind.ModelsInstallRefused);
    }

    [Test]
    public async Task A_key_the_service_does_not_accept_ends_the_pass_and_is_not_used_again()
    {
        Listed();
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(SpeechModelInstallOutcome.NotAllowed);

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.NeedsAdminKey);
        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.NeedsAdminKey);

        await _client.Received(1).InstallAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        _status.IsInstallKeyRefused(InstallKey).ShouldBeTrue();
        _status.IsInstallKeyRefused("another-key").ShouldBeFalse();
        _status.StateOf(SpeechModelIds.Recognition).ShouldBe(SpeechModelInstallState.NeedsAdminKey);
        _status.Explain(SpeechFailureKind.Refused, SpeechModelIds.Recognition).ShouldBe(SpeechFailureKind.ModelsInstallNeedsAdminKey);
        string.Join(Environment.NewLine, _logs.AllText).ShouldNotContain(InstallKey);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public async Task Without_an_install_key_a_missing_model_is_installed_keyless(string? installKey)
    {
        _speech.InstallKey = installKey;
        Listed(SpeechModelIds.Recognition);

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.Ready);

        await _client.Received(1).InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Voice, Arg.Any<CancellationToken>());
        _status.StateOf(SpeechModelIds.Recognition).ShouldBe(SpeechModelInstallState.Ready);
    }

    [Test]
    public async Task A_keyless_installation_the_service_refuses_needs_the_admin_key_and_is_not_posted_again()
    {
        _speech.InstallKey = null;
        Listed(SpeechModelIds.Recognition);
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(SpeechModelInstallOutcome.NotAllowed);

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.NeedsAdminKey);
        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.NeedsAdminKey);

        await _client.Received(1).InstallAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        _status.Explain(SpeechFailureKind.VoiceNotInstalled, SpeechModelIds.Voice).ShouldBe(SpeechFailureKind.ModelsInstallNeedsAdminKey);
    }

    [Test]
    public async Task A_refused_install_key_never_falls_back_to_a_keyless_installation()
    {
        Listed();
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(SpeechModelInstallOutcome.NotAllowed);

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.NeedsAdminKey);

        _status.IsInstallKeyRefused(InstallKey).ShouldBeTrue();
        _status.IsInstallKeyRefused(null).ShouldBeFalse();
        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.NeedsAdminKey);
        await _client.Received(1).InstallAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [TestCase(SpeechModelInstallOutcome.ServiceError, SpeechModelInstallState.FailedWillRetry)]
    [TestCase(SpeechModelInstallOutcome.Unreachable, SpeechModelInstallState.FailedWillRetry)]
    [TestCase(SpeechModelInstallOutcome.InProgress, SpeechModelInstallState.Installing)]
    public async Task A_keyless_installation_keeps_retrying_after_a_service_error_no_answer_or_a_running_installation(
        SpeechModelInstallOutcome outcome, SpeechModelInstallState expected)
    {
        _speech.InstallKey = null;
        Listed(SpeechModelIds.Recognition);
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(outcome);

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(expected);
        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(expected);

        await _client.Received(2).InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Voice, Arg.Any<CancellationToken>());
        _status.IsInstallKeyRefused(null).ShouldBeFalse();
    }

    [Test]
    public async Task Without_an_install_key_every_listed_model_is_ready()
    {
        _speech.InstallKey = null;
        Listed(SpeechModelIds.Recognition, SpeechModelIds.Voice);

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.Ready);

        await _client.DidNotReceiveWithAnyArgs().InstallAsync(default!, default!, default);
    }

    [Test]
    public async Task A_refused_recognition_model_still_lets_the_voice_be_installed()
    {
        Listed();
        _client.InstallAsync(Arg.Any<string>(), SpeechModelIds.Recognition, Arg.Any<CancellationToken>()).Returns(SpeechModelInstallOutcome.Refused);

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.Refused);

        await _client.Received(1).InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Voice, Arg.Any<CancellationToken>());
        _status.Explain(SpeechFailureKind.VoiceNotInstalled, SpeechModelIds.Voice).ShouldBe(SpeechFailureKind.VoiceNotInstalled);
    }

    [Test]
    public async Task With_a_cloud_model_only_the_voice_is_installed()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.CloudGroq };
        Listed();

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.Ready);

        await _client.Received(1).InstallAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _client.Received(1).InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Voice, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task When_the_chosen_model_is_refused_parakeet_is_installed_in_its_place_and_only_the_missing_model_is_explained()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.Ribbon };
        Listed();
        _client.InstallAsync(Arg.Any<string>(), SpeechModelIds.Ribbon, Arg.Any<CancellationToken>()).Returns(SpeechModelInstallOutcome.Refused);

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.Refused);

        await _client.Received(1).InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Recognition, Arg.Any<CancellationToken>());
        _status.RecognitionModelFor(SpeechModelIds.Ribbon).ShouldBe(SpeechModelIds.Recognition);
        _status.StateOf(SpeechModelIds.Ribbon).ShouldBe(SpeechModelInstallState.Refused);
        _status.Explain(SpeechFailureKind.Refused, SpeechModelIds.Recognition).ShouldBe(SpeechFailureKind.Refused);
        _status.Explain(SpeechFailureKind.Refused, SpeechModelIds.Voice).ShouldBe(SpeechFailureKind.Refused);
        _status.Explain(SpeechFailureKind.Refused, SpeechModelIds.Ribbon).ShouldBe(SpeechFailureKind.ModelsInstallRefused);
    }

    [Test]
    public async Task The_chosen_recognition_model_is_installed_and_parakeet_answers_until_it_is_there()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.Ribbon };
        Listed(SpeechModelIds.Recognition, SpeechModelIds.Voice);
        var during = new List<(string Model, SpeechModelInstallState State)>();
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(_ =>
        {
            during.Add((_status.RecognitionModelFor(SpeechModelIds.Ribbon), _status.StateOf(SpeechModelIds.Ribbon)));
            return SpeechModelInstallOutcome.Installed;
        });

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.Ready);

        await _client.Received(1).InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Ribbon, Arg.Any<CancellationToken>());
        during.ShouldBe([(SpeechModelIds.Recognition, SpeechModelInstallState.Installing)]);
        _status.RecognitionModelFor(SpeechModelIds.Ribbon).ShouldBe(SpeechModelIds.Ribbon);
        _status.StateOf(SpeechModelIds.Ribbon).ShouldBe(SpeechModelInstallState.Ready);
    }

    [Test]
    public async Task While_a_model_is_installed_the_state_is_installing()
    {
        Listed();
        var seen = new List<SpeechModelInstallState>();
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(_ =>
        {
            seen.Add(_status.Current);
            return SpeechModelInstallOutcome.Installed;
        });
        _status.Set(SpeechModelInstallState.FailedWillRetry);

        await Installer().RunOnceAsync(CancellationToken.None);

        seen.ShouldBe([SpeechModelInstallState.Installing, SpeechModelInstallState.Installing]);
    }

    [Test]
    public async Task A_model_the_service_is_installing_already_is_no_failure_and_the_state_stays_installing()
    {
        Listed(SpeechModelIds.Recognition);
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(SpeechModelInstallOutcome.InProgress);

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.Installing);

        _status.Current.ShouldBe(SpeechModelInstallState.Installing);
        _status.Explain(SpeechFailureKind.VoiceNotInstalled, SpeechModelIds.Voice).ShouldBe(SpeechFailureKind.ModelsInstalling);
    }

    [TestCase(SpeechModelInstallOutcome.Refused, SpeechModelInstallState.Refused)]
    [TestCase(SpeechModelInstallOutcome.ServiceError, SpeechModelInstallState.FailedWillRetry)]
    public async Task A_failure_wins_over_a_model_in_progress(SpeechModelInstallOutcome voice, SpeechModelInstallState expected)
    {
        Listed();
        _client.InstallAsync(Arg.Any<string>(), SpeechModelIds.Recognition, Arg.Any<CancellationToken>()).Returns(SpeechModelInstallOutcome.InProgress);
        _client.InstallAsync(Arg.Any<string>(), SpeechModelIds.Voice, Arg.Any<CancellationToken>()).Returns(voice);

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(expected);
    }

    [Test]
    public async Task A_service_error_wins_over_a_refusal_so_the_pass_is_tried_again()
    {
        Listed();
        _client.InstallAsync(Arg.Any<string>(), SpeechModelIds.Recognition, Arg.Any<CancellationToken>()).Returns(SpeechModelInstallOutcome.Refused);
        _client.InstallAsync(Arg.Any<string>(), SpeechModelIds.Voice, Arg.Any<CancellationToken>()).Returns(SpeechModelInstallOutcome.ServiceError);

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.FailedWillRetry);
    }

    [Test]
    public async Task With_speech_off_nothing_is_asked_and_it_is_not_needed()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.None };

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.NotNeeded);

        _status.Current.ShouldBe(SpeechModelInstallState.NotNeeded);
        await _client.DidNotReceiveWithAnyArgs().ListInstalledAsync(default!, default);
        await _client.DidNotReceiveWithAnyArgs().InstallAsync(default!, default!, default);
    }

    [Test]
    public async Task Without_a_local_speech_service_nothing_is_asked_and_it_is_not_needed()
    {
        _speech.LocalSttAvailable = false;
        Listed();

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.NotNeeded);

        _status.Current.ShouldBe(SpeechModelInstallState.NotNeeded);
        await _client.DidNotReceiveWithAnyArgs().ListInstalledAsync(default!, default);
        await _client.DidNotReceiveWithAnyArgs().InstallAsync(default!, default!, default);
    }

    [Test]
    public async Task Without_voice_output_the_voice_is_not_installed_and_reads_as_not_installed()
    {
        _speech.InstallVoiceModel = false;
        Listed();

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.Ready);

        await _client.Received(1).InstallAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _client.Received(1).InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Recognition, Arg.Any<CancellationToken>());
        _status.Explain(SpeechFailureKind.VoiceNotInstalled, SpeechModelIds.Voice).ShouldBe(SpeechFailureKind.VoiceNotInstalled);
    }

    [Test]
    public async Task Extra_ids_of_the_app_are_installed_last_and_once()
    {
        _speech.AdditionalModelIds = [SpeechModelIds.Ribbon, SpeechModelIds.Voice, SpeechModelIds.Ribbon];
        Listed();

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.Ready);

        await _client.Received(3).InstallAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        Received.InOrder(() =>
        {
            _client.InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Recognition, Arg.Any<CancellationToken>());
            _client.InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Voice, Arg.Any<CancellationToken>());
            _client.InstallAsync(TestSpeechTarget.LocalAddress, SpeechModelIds.Ribbon, Arg.Any<CancellationToken>());
        });
    }

    [Test]
    public async Task An_unknown_extra_id_does_not_keep_the_listed_models_from_reading_as_ready()
    {
        _speech.AdditionalModelIds = ["no-such-model"];
        Listed(SpeechModelIds.Recognition, SpeechModelIds.Voice);
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(SpeechModelInstallOutcome.UnknownModel);

        (await Installer().RunOnceAsync(CancellationToken.None)).ShouldBe(SpeechModelInstallState.Refused);

        _status.StateOf(SpeechModelIds.Recognition).ShouldBe(SpeechModelInstallState.Ready);
        _status.Explain(SpeechFailureKind.Refused, SpeechModelIds.Voice).ShouldBe(SpeechFailureKind.Refused);
    }

    [Test]
    public async Task Every_installation_call_writes_one_duration_line_with_ids_only()
    {
        Listed(SpeechModelIds.Recognition);
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(_ =>
        {
            _time.Advance(TimeSpan.FromMilliseconds(1234));
            return SpeechModelInstallOutcome.Installed;
        });

        await Installer().RunOnceAsync(CancellationToken.None);

        var line = _logs.Entries.Single(entry => entry.Template == SpeechModelInstaller.DurationTemplate);
        line.Message.ShouldBe($"Speech model install: {SpeechModelIds.Voice} 1234 ms, outcome Installed");
    }

    private SpeechModelInstaller Installer()
    {
        var options = Options.Create(new CogiArtCommonOptions { Speech = _speech });
        return new SpeechModelInstaller(
            _repository, new LocalSpeechTarget(options), _client, _status, options, _time, new CapturingLogger<SpeechModelInstaller>(_logs));
    }

    private void Listed(params string[] ids) =>
        _client.ListInstalledAsync(default!, default).ReturnsForAnyArgs((IReadOnlySet<string>?)ids.ToHashSet(StringComparer.Ordinal));
}
