// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Synthesis;
using CogiArt.Common.Api.Speech.Voice;
using CogiArt.Common.Api.Tests.Testing;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// Whether the voice can be used now: the configured service is asked whenever the local engine applies (stored, or by default without
/// a row); with speech switched off it is not configured and nothing is asked. The switch for spoken replies and the voice are always
/// part of the answer and never decide readiness. Before the voice check the list of models is refreshed (at most once in 30
/// seconds); the installer owns the state, so a missing voice reads as installing while it installs, and as not installed once it is
/// ready (for example in an app that does not install the voice).
/// </summary>
[TestFixture]
public class VoiceStatusServiceTests
{
    private const string Voice = "supertonic:F3";

    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    private FakeSpeechSettingsRepository _repository = null!;
    private ILocalTtsClient _client = null!;
    private ILocalSpeechModelsClient _modelsClient = null!;
    private SpeechModelInstallStatus _models = null!;
    private SpeechModelInstallTrigger _trigger = new();
    private VoiceStatusService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _client = Substitute.For<ILocalTtsClient>();
        _client.CheckVoiceInstalledAsync(default!, default).ReturnsForAnyArgs((SpeechFailureKind?)null);
        _modelsClient = Substitute.For<ILocalSpeechModelsClient>();
        _modelsClient.ListInstalledAsync(default!, default).ReturnsForAnyArgs((IReadOnlySet<string>?)null);
        _models = ReadyModels.Create();
        var target = TestSpeechTarget.Create();
        _service = new VoiceStatusService(
            _repository, target, _client, _models, new SpeechModelInventory(_modelsClient, target, _models, _trigger, new ManualTimeProvider(Now)));
    }

    [Test]
    public async Task Without_a_stored_row_the_configured_service_is_asked_with_the_defaults()
    {
        var status = await _service.GetAsync(CancellationToken.None);

        status.Ready.ShouldBeTrue();
        status.Reason.ShouldBeNull();
        status.SpokenReplies.ShouldBeTrue();
        status.ReplyVoice.ShouldBe(SpeechVoiceIds.Default);
        await _client.Received(1).CheckVoiceInstalledAsync(TestSpeechTarget.LocalAddress, Arg.Any<CancellationToken>());
    }

    [TestCase(null, false)]
    [TestCase(true, true)]
    [TestCase(false, true)]
    public async Task It_says_whether_the_owner_ever_set_the_switch_for_spoken_replies(bool? stored, bool chosen)
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, SpokenReplies = stored };

        (await _service.GetAsync(CancellationToken.None)).RepliesChosen.ShouldBe(chosen);
    }

    [Test]
    public async Task Without_a_stored_row_the_switch_was_never_set() =>
        (await _service.GetAsync(CancellationToken.None)).RepliesChosen.ShouldBeFalse();

    [Test]
    public async Task With_speech_off_it_is_not_configured_with_the_stored_choice_and_the_service_is_not_asked()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.None, SpokenReplies = false, ReplyVoice = Voice };

        var status = await _service.GetAsync(CancellationToken.None);

        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(SpeechFailureKind.NotConfigured);
        status.SpokenReplies.ShouldBeFalse();
        status.ReplyVoice.ShouldBe(Voice);
        await _client.DidNotReceiveWithAnyArgs().CheckVoiceInstalledAsync(default!, default);
        await _modelsClient.DidNotReceiveWithAnyArgs().ListInstalledAsync(default!, default);
    }

    [Test]
    public async Task A_service_that_lists_the_voice_is_ready_also_with_the_switch_off()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, SpokenReplies = false, ReplyVoice = Voice };

        var status = await _service.GetAsync(CancellationToken.None);

        status.Ready.ShouldBeTrue();
        status.Reason.ShouldBeNull();
        status.SpokenReplies.ShouldBeFalse();
        await _client.Received(1).CheckVoiceInstalledAsync(TestSpeechTarget.LocalAddress, Arg.Any<CancellationToken>());
    }

    [TestCase(SpeechFailureKind.VoiceNotInstalled)]
    [TestCase(SpeechFailureKind.Unreachable)]
    [TestCase(SpeechFailureKind.Refused)]
    [TestCase(SpeechFailureKind.BadAnswer)]
    public async Task A_failure_of_the_service_is_the_reason(SpeechFailureKind kind)
    {
        _client.CheckVoiceInstalledAsync(default!, default).ReturnsForAnyArgs(kind);

        var status = await _service.GetAsync(CancellationToken.None);

        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(kind);
        status.Models.ShouldBe(SpeechModelInstallState.Ready);
    }

    [TestCase(SpeechModelInstallState.Installing, SpeechFailureKind.ModelsInstalling)]
    [TestCase(SpeechModelInstallState.FailedWillRetry, SpeechFailureKind.ModelsInstallRetrying)]
    public async Task A_missing_voice_while_the_models_are_installed_says_so(SpeechModelInstallState state, SpeechFailureKind expected)
    {
        _models.NoneYet(state);
        _client.CheckVoiceInstalledAsync(default!, default).ReturnsForAnyArgs(SpeechFailureKind.VoiceNotInstalled);

        var status = await _service.GetAsync(CancellationToken.None);

        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(expected);
        status.Models.ShouldBe(state);
    }

    [Test]
    public async Task An_unreachable_service_stays_unreachable_while_the_models_are_installed()
    {
        _models.Set(SpeechModelInstallState.Installing);
        _client.CheckVoiceInstalledAsync(default!, default).ReturnsForAnyArgs(SpeechFailureKind.Unreachable);

        (await _service.GetAsync(CancellationToken.None)).Reason.ShouldBe(SpeechFailureKind.Unreachable);
    }

    [Test]
    public async Task With_speech_off_the_state_of_the_models_is_part_of_the_answer()
    {
        _models.Set(SpeechModelInstallState.NotNeeded);
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.None };

        (await _service.GetAsync(CancellationToken.None)).Models.ShouldBe(SpeechModelInstallState.NotNeeded);
    }

    [Test]
    public async Task While_the_installer_installs_a_missing_voice_reads_as_installing_and_the_refresh_wakes_the_installer()
    {
        _models.NoneYet(SpeechModelInstallState.Installing);
        _modelsClient.ListInstalledAsync(default!, default)
            .ReturnsForAnyArgs(new HashSet<string>([SpeechModelIds.Recognition], StringComparer.Ordinal));
        _client.CheckVoiceInstalledAsync(default!, default).ReturnsForAnyArgs(SpeechFailureKind.VoiceNotInstalled);

        var status = await _service.GetAsync(CancellationToken.None);

        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(SpeechFailureKind.ModelsInstalling);
        status.Models.ShouldBe(SpeechModelInstallState.Installing);
        await _modelsClient.Received(1).ListInstalledAsync(TestSpeechTarget.LocalAddress, Arg.Any<CancellationToken>());
        _trigger.WaitAsync(CancellationToken.None).IsCompleted.ShouldBeTrue();
    }

    [Test]
    public async Task Once_the_installer_is_ready_a_missing_voice_reads_as_not_installed()
    {
        _models.Set(SpeechModelInstallState.Ready);
        _models.SetInstalled(new HashSet<string>([SpeechModelIds.Recognition], StringComparer.Ordinal));
        _modelsClient.ListInstalledAsync(default!, default)
            .ReturnsForAnyArgs(new HashSet<string>([SpeechModelIds.Recognition], StringComparer.Ordinal));
        _client.CheckVoiceInstalledAsync(default!, default).ReturnsForAnyArgs(SpeechFailureKind.VoiceNotInstalled);

        var status = await _service.GetAsync(CancellationToken.None);

        status.Reason.ShouldBe(SpeechFailureKind.VoiceNotInstalled);
        status.Models.ShouldBe(SpeechModelInstallState.Ready);
    }

    [Test]
    public async Task The_inventory_is_asked_at_most_once_in_thirty_seconds()
    {
        await _service.GetAsync(CancellationToken.None);
        await _service.GetAsync(CancellationToken.None);

        await _modelsClient.Received(1).ListInstalledAsync(TestSpeechTarget.LocalAddress, Arg.Any<CancellationToken>());
        await _client.Received(2).CheckVoiceInstalledAsync(TestSpeechTarget.LocalAddress, Arg.Any<CancellationToken>());
    }
    [Test]
    public async Task A_hanging_service_answers_the_voice_status_within_one_models_timeout()
    {
        var time = new ManualTimeProvider(Now);
        var hanging = new FakeLocalSttService(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(LocalSttContract.HttpClientName)
            .Returns(_ => new HttpClient(hanging, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan });
        var logs = new LogCapture();
        var target = TestSpeechTarget.Create();
        var service = new VoiceStatusService(
            _repository,
            target,
            new LocalTtsClient(factory, new CapturingLogger<LocalTtsClient>(logs), time),
            _models,
            new SpeechModelInventory(new LocalSttClient(factory, new CapturingLogger<LocalSttClient>(logs), time), target, _models, new SpeechModelInstallTrigger(), time));

        var call = service.GetAsync(CancellationToken.None);
        var deadline = DateTime.UtcNow.AddSeconds(2);
        while (time.TimersCreated < 2 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        time.Advance(TimeSpan.FromSeconds(SpeechRules.ModelsTimeoutSeconds) + TimeSpan.FromMilliseconds(100));
        var status = await call.WaitAsync(TimeSpan.FromSeconds(10));

        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(SpeechFailureKind.Unreachable);
    }
}
