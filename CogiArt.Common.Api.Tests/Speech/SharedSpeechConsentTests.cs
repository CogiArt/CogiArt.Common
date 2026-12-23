// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.PostProcess;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Shared;
using CogiArt.Common.Api.Speech.Shared.Consent;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// Shared settings that would send audio or text to a cloud service the app did not send it to before wait for the owner's consent.
/// </summary>
[TestFixture]
public class SharedSpeechConsentTests
{
    private static readonly CloudSpeechModel First = CloudSpeechModels.All[0];
    private static readonly CloudSpeechModel Second = CloudSpeechModels.All[1];

    private FakeSpeechSettingsRepository _own = null!;
    private FakeSharedContent _content = null!;
    private FakeCorrectionModel? _model;
    private string _address = FakeCloudSpeechProviderSource.BaseAddress;

    [SetUp]
    public void SetUp()
    {
        _own = new FakeSpeechSettingsRepository();
        _content = new FakeSharedContent();
        _model = null;
        _address = FakeCloudSpeechProviderSource.BaseAddress;
    }

    [TestCase(SpeechEngine.LocalStt)]
    [TestCase(SpeechEngine.None)]
    public async Task A_local_or_switched_off_app_keeps_its_own_recognition_until_consent(SpeechEngine engine)
    {
        _own.Stored = new SpeechSetting { Id = 1, Engine = engine };
        Share(First.Id);

        var found = await FindAsync();

        (found.Engine, found.RecognitionModel).ShouldBe((engine, SpeechModelIds.Recognition));
        (await Questions()).ShouldBe([Question(First)]);
    }

    [Test]
    public async Task An_app_where_nothing_was_chosen_is_asked_too()
    {
        Share(First.Id);

        (await FindAsync()).RecognitionModel.ShouldBe(SpeechModelIds.Recognition);
    }

    [Test]
    public async Task Without_a_local_service_nothing_is_sent_before_consent()
    {
        Share(First.Id);

        (await FindAsync(TestSpeechTarget.WithoutLocalStt())).Engine.ShouldBe(SpeechEngine.None);
    }

    [Test]
    public async Task The_consent_applies_the_source_and_holds_for_this_service_only()
    {
        Share(First.Id);

        (await Gate().ConsentAsync(Question(First), Shared(), _own.Stored, CancellationToken.None))
            .ShouldBeTrue();

        (await FindAsync()).RecognitionModel.ShouldBe(First.Id);
        (await Questions()).ShouldBeEmpty();

        Share(Second.Id);
        (await FindAsync()).RecognitionModel.ShouldBe(SpeechModelIds.Recognition);
        (await Questions()).ShouldBe([Question(Second)]);
    }

    [Test]
    public async Task A_consent_nobody_asked_for_is_not_stored()
    {
        Share(First.Id);

        (await Gate().ConsentAsync(Question(Second), Shared(), _own.Stored, CancellationToken.None))
            .ShouldBeFalse();
    }

    [Test]
    public async Task An_own_choice_of_the_same_provider_nobody_agreed_to_leaves_speech_off()
    {
        _own.Stored = new SpeechSetting { Id = 1, Engine = SpeechEngine.LocalStt, RecognitionModel = First.Id };
        Share(First.Id);

        (await FindAsync()).Engine.ShouldBe(SpeechEngine.None);
        (await Questions()).ShouldBe([Question(First)]);
    }

    [Test]
    public async Task A_consent_taken_back_stops_speech_although_the_own_choice_is_the_same_provider()
    {
        await ChooseAsync(First.Id);
        Share(First.Id);
        (await FindAsync()).Engine.ShouldBe(SpeechEngine.LocalStt);

        (await Gate().WithdrawAsync(Question(First), CancellationToken.None)).ShouldBeTrue();

        (await FindAsync()).Engine.ShouldBe(SpeechEngine.None);
    }

    [Test]
    public async Task Saving_alone_records_no_agreement()
    {
        await Repository().SaveAsync(SpeechEngine.LocalStt, null, null, null, null, First.Id, DateTime.UtcNow, CancellationToken.None);

        (await Pending()).ShouldBe([Question(First)]);
    }

    [Test]
    public async Task The_same_name_at_another_host_is_asked_again_while_the_own_correction_is_on()
    {
        _own.Stored = new SpeechSetting { Id = 1, Engine = SpeechEngine.LocalStt, AiCorrection = true };
        _model = FakeCorrectionModel.Says(string.Empty);
        _model.CloudService = new SpeechCloudService("Cloud", "a.example.com");
        Share(SpeechModelIds.Recognition);
        await Gate().ConsentAsync((await Questions()).Single(), Shared(), _own.Stored, CancellationToken.None);
        (await FindAsync()).AiCorrection.ShouldBe(true);

        _model.CloudService = new SpeechCloudService("Cloud", "b.example.com");

        (await FindAsync()).AiCorrection.ShouldBe(false);
        (await Questions()).ShouldBe([new SpeechCloudQuestion(SpeechCloudKinds.Correction, "Cloud", "b.example.com")]);
    }

    [Test]
    public async Task A_correction_never_chosen_is_asked_for_a_cloud_model()
    {
        _model = FakeCorrectionModel.Says(string.Empty);
        Share(SpeechModelIds.Recognition);

        (await FindAsync()).AiCorrection.ShouldBe(false);
        (await Questions()).ShouldHaveSingleItem().Kind.ShouldBe(SpeechCloudKinds.Correction);
    }

    [Test]
    public async Task A_consent_taken_back_asks_again()
    {
        Share(First.Id);
        await Gate().ConsentAsync(Question(First), Shared(), _own.Stored, CancellationToken.None);
        (await Gate().ApplyAsync(Shared(), _own.Stored, CancellationToken.None)).Agreed.ShouldBe([Question(First)]);

        (await Gate().WithdrawAsync(Question(First), CancellationToken.None)).ShouldBeTrue();

        (await Questions()).ShouldBe([Question(First)]);
    }

    [Test]
    public async Task A_cloud_correction_the_app_did_not_use_waits_for_consent()
    {
        _own.Stored = new SpeechSetting { Id = 1, Engine = SpeechEngine.LocalStt, AiCorrection = false };
        _model = FakeCorrectionModel.Says(string.Empty);
        Share(SpeechModelIds.Recognition);

        (await FindAsync()).AiCorrection.ShouldBe(false);
        var question = (await Questions()).ShouldHaveSingleItem();
        question.Kind.ShouldBe(SpeechCloudKinds.Correction);

        await Gate().ConsentAsync(question, Shared(), _own.Stored, CancellationToken.None);
        (await FindAsync()).AiCorrection.ShouldBe(true);
    }

    [Test]
    public async Task A_local_correction_model_needs_no_consent()
    {
        _own.Stored = new SpeechSetting { Id = 1, Engine = SpeechEngine.LocalStt, AiCorrection = false };
        _model = FakeCorrectionModel.Says(string.Empty);
        _model.CloudService = null;
        Share(SpeechModelIds.Recognition);

        (await FindAsync()).AiCorrection.ShouldBe(true);
    }

    [Test]
    public async Task An_own_cloud_choice_is_asked_again_when_the_provider_moved_to_another_host()
    {
        await ChooseAsync(First.Id);
        (await OwnAsync()).Engine.ShouldBe(SpeechEngine.LocalStt);
        (await Pending()).ShouldBeEmpty();

        _address = "https://elsewhere.test/v1/";

        (await OwnAsync()).Engine.ShouldBe(SpeechEngine.None);
        var question = (await Pending()).ShouldHaveSingleItem();
        question.Host.ShouldBe("elsewhere.test");

        (await Consents().ConsentAsync(question, CancellationToken.None)).ShouldBeTrue();
        (await OwnAsync()).Engine.ShouldBe(SpeechEngine.LocalStt);
    }

    [Test]
    public async Task A_host_with_letters_of_another_script_is_named_in_its_ascii_form()
    {
        _address = "https://api.\u043Epenai.com/v1/";
        Share(First.Id);

        (await Questions()).ShouldHaveSingleItem().Host.ShouldStartWith("api.xn--");
    }

    [Test]
    public async Task An_own_local_choice_is_never_asked_about()
    {
        await ChooseAsync(SpeechModelIds.Recognition);
        _address = "https://elsewhere.test/v1/";

        (await OwnAsync()).Engine.ShouldBe(SpeechEngine.LocalStt);
        (await Pending()).ShouldBeEmpty();
    }

    [Test]
    public async Task Adopting_keeps_an_own_cloud_choice_the_owner_allowed_while_the_source_waits()
    {
        await ChooseAsync(Second.Id);
        Share(First.Id);

        await AdoptAsync();

        _own.Stored!.RecognitionModel.ShouldBe(Second.Id);
    }

    [Test]
    public async Task Adopting_takes_no_cloud_model_nobody_allowed()
    {
        _own.Stored = new SpeechSetting { Id = 1, Engine = SpeechEngine.LocalStt, RecognitionModel = Second.Id };
        Share(First.Id);

        await AdoptAsync();

        _own.Stored!.RecognitionModel.ShouldBe(SpeechModelIds.Recognition);
    }

    private Task AdoptAsync()
    {
        var reader = new SharedSpeechReader(_content, TestSpeechTarget.Create());
        return new AppLinkSharedAdopter(_content, TimeProvider.System, reader, Repository(), consent: Consents()).CopyAsync(CancellationToken.None);
    }

    // What the settings service does when the owner chooses.
    private async Task ChooseAsync(string model)
    {
        await Repository().SaveAsync(SpeechEngine.LocalStt, null, null, null, null, model, DateTime.UtcNow, CancellationToken.None);
        await Consents().RememberAsync(model, CancellationToken.None);
    }

    private async Task<SpeechSetting> OwnAsync() => (await Repository().FindAsync(CancellationToken.None))!;

    private SharedSpeechSettingsRepository Repository() =>
        new(_own, new SharedSpeechReader(_content, TestSpeechTarget.Create()), Gate());

    private SharedSpeechConsentService Consents() => new(_own, new SharedSpeechReader(_content, TestSpeechTarget.Create()), Gate());

    private Task<IReadOnlyList<SpeechCloudQuestion>> Pending() => Consents().PendingAsync(CancellationToken.None);

    private static SpeechCloudQuestion Question(CloudSpeechModel model) =>
        new(SpeechCloudKinds.Recognition, model.ServiceName, "cloud.test");

    private void Share(string model) =>
        _content.Sections[AppLinkProtocol.SpeechSection] = JsonSerializer.SerializeToUtf8Bytes(
            new SharedSpeechSettings(SpeechEngine.LocalStt, true, "supertonic:F1", true, true, model, 800), AppLinkJson.Options);

    private SharedSpeechSettings Shared() => SharedSpeechReader.Parse(_content.Sections[AppLinkProtocol.SpeechSection])!;

    private SharedSpeechGate Gate(LocalSpeechTarget? target = null)
    {
        var resolver = new AppSpeechCorrectionModelResolver(_model);
        return new SharedSpeechGate(
            target ?? TestSpeechTarget.Create(), new SpeechCloudConsents(_content, new FakeSharedSectionStore(_content)), resolver,
            new NoSpeechPostProcessModel(), Options.Create(new CogiArtCommonOptions()),
            new FakeCloudSpeechProviderSource(First.ProviderId, Second.ProviderId) { Handler = new HttpClientHandler(), Address = _address });
    }

    private async Task<SpeechSetting> FindAsync(LocalSpeechTarget? target = null) =>
        (await new SharedSpeechSettingsRepository(
                _own, new SharedSpeechReader(_content, target ?? TestSpeechTarget.Create()), Gate(target))
            .FindAsync(CancellationToken.None))!;

    private async Task<IReadOnlyList<SpeechCloudQuestion>> Questions() =>
        (await Gate().ApplyAsync(Shared(), _own.Stored, CancellationToken.None)).Questions;
}
