// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Shared;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Tests.Testing;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// The speech status asks the configured service whenever the local engine applies (stored, or by default without a row); with speech
/// switched off it is not configured and nothing is asked. A service that answers success is ready, one that does not answer is
/// unreachable, one that answers an error is refused. A reachable service is asked for its models at most once in 30 seconds; a
/// listed chosen model is ready, an unlisted one is on its way; the status never installs. A cloud model is ready only when the app
/// names its provider as usable, and then the local service is not asked.
/// </summary>
[TestFixture]
public class SpeechStatusServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    private FakeSpeechSettingsRepository _repository = null!;
    private ILocalSttClient _client = null!;
    private ILocalSpeechModelsClient _modelsClient = null!;
    private SpeechModelInstallStatus _models = null!;
    private ManualTimeProvider _time = null!;
    private SpeechModelInventory _inventory = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _client = Substitute.For<ILocalSttClient>();
        _client.CheckHealthAsync(default!, default).ReturnsForAnyArgs((SpeechFailureKind?)null);
        _modelsClient = Substitute.For<ILocalSpeechModelsClient>();
        _modelsClient.ListInstalledAsync(default!, default)
            .ReturnsForAnyArgs(new HashSet<string>(SpeechModelIds.All, StringComparer.Ordinal));
        _models = new SpeechModelInstallStatus();
        _time = new ManualTimeProvider(Now);
        _inventory = new SpeechModelInventory(_modelsClient, TestSpeechTarget.Create(), _models, new SpeechModelInstallTrigger(), _time);
    }

    [Test]
    public async Task Without_a_stored_row_the_local_engine_applies_and_the_configured_service_is_asked()
    {
        var status = await Service().GetAsync(CancellationToken.None);

        status.Engine.ShouldBe(SpeechEngine.LocalStt);
        status.Ready.ShouldBeTrue();
        status.Reason.ShouldBeNull();
        status.ChosenModel.ShouldBe(SpeechModelInstallState.Ready);
        status.LocalRecognition.ShouldBeTrue();
        await _client.Received(1).CheckHealthAsync(TestSpeechTarget.LocalAddress, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_chosen_model_that_is_not_there_yet_is_named_as_installing_while_speech_stays_ready()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.Ribbon };

        var status = await Service().GetAsync(CancellationToken.None);

        status.Ready.ShouldBeTrue();
        status.ChosenModel.ShouldBe(SpeechModelInstallState.Installing);
    }

    [Test]
    public async Task A_listed_chosen_model_is_ready()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.Ribbon };
        _modelsClient.ListInstalledAsync(default!, default)
            .ReturnsForAnyArgs(new HashSet<string>([SpeechModelIds.Recognition, SpeechModelIds.Ribbon], StringComparer.Ordinal));

        (await Service().GetAsync(CancellationToken.None)).ChosenModel.ShouldBe(SpeechModelInstallState.Ready);
        _models.Current.ShouldBe(SpeechModelInstallState.Installing);
    }

    [Test]
    public async Task The_status_refreshes_the_installed_models_and_never_installs()
    {
        await Service().GetAsync(CancellationToken.None);
        _time.Advance(TimeSpan.FromSeconds(SpeechModelInventory.FreshSeconds - 1));
        await Service().GetAsync(CancellationToken.None);

        await _modelsClient.Received(1).ListInstalledAsync(TestSpeechTarget.LocalAddress, Arg.Any<CancellationToken>());
        await _modelsClient.DidNotReceiveWithAnyArgs().InstallAsync(default!, default!, default);

        _time.Advance(TimeSpan.FromSeconds(1));
        await Service().GetAsync(CancellationToken.None);

        await _modelsClient.Received(2).ListInstalledAsync(TestSpeechTarget.LocalAddress, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_list_without_an_answer_changes_nothing()
    {
        _modelsClient.ListInstalledAsync(default!, default).ReturnsForAnyArgs((IReadOnlySet<string>?)null);

        var status = await Service().GetAsync(CancellationToken.None);

        status.Ready.ShouldBeTrue();
        status.ChosenModel.ShouldBe(SpeechModelInstallState.Installing);
        _models.Current.ShouldBe(SpeechModelInstallState.Installing);
    }

    [TestCase(true, null)]
    [TestCase(false, SpeechFailureKind.CloudKeyMissing)]
    public async Task With_a_cloud_model_the_key_of_its_provider_decides_and_the_local_service_is_not_asked(bool hasKey, SpeechFailureKind? reason)
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.CloudGroq };
        ICloudSpeechProviderSource source = hasKey ? new FakeCloudSpeechProviderSource(CloudSpeechModels.GroqProviderId) : new NoCloudSpeechProviders();

        var status = await Service(source).GetAsync(CancellationToken.None);

        status.ShouldBe(new SpeechStatus(SpeechEngine.LocalStt, hasKey, reason, SpeechModelInstallState.NotNeeded));
        status.LocalRecognition.ShouldBeFalse();
        await _client.DidNotReceiveWithAnyArgs().CheckHealthAsync(default!, default);
        await _modelsClient.DidNotReceiveWithAnyArgs().ListInstalledAsync(default!, default);
    }

    [Test]
    public async Task With_the_engine_off_it_is_not_configured_and_the_service_is_not_asked()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.None };

        var status = await Service().GetAsync(CancellationToken.None);

        status.Engine.ShouldBe(SpeechEngine.None);
        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(SpeechFailureKind.NotConfigured);
        status.LocalRecognition.ShouldBeFalse();
        await _client.DidNotReceiveWithAnyArgs().CheckHealthAsync(default!, default);
    }

    [TestCase(SpeechFailureKind.Unreachable)]
    [TestCase(SpeechFailureKind.Refused)]
    public async Task A_service_that_fails_is_not_ready_for_the_reason_it_gave_and_its_models_are_not_asked(SpeechFailureKind reason)
    {
        _client.CheckHealthAsync(default!, default).ReturnsForAnyArgs((SpeechFailureKind?)reason);

        var status = await Service().GetAsync(CancellationToken.None);

        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(reason);
        status.LocalRecognition.ShouldBeTrue();
        await _modelsClient.DidNotReceiveWithAnyArgs().ListInstalledAsync(default!, default);
    }

    private SpeechStatusService Service(ICloudSpeechProviderSource? source = null) =>
        new(_repository, TestSpeechTarget.Create(), _client, new CloudSpeechProviders(source ?? new NoCloudSpeechProviders()), _models, _inventory,
            new SharedSpeechReader(new NoAppLinkSharedContent(), TestSpeechTarget.Create()));
}
