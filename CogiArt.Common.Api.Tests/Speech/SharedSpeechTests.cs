// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using System.Text.Json;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Shared;
using CogiArt.Common.Api.Speech.Shared.Consent;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.PostProcess;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;
using CogiArt.Common.Api.Speech.Voice;
using CogiArt.Common.Api.Tests.Testing;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// Speech settings taken from a linked source lie over the app's own row, which stays as it was; a local model without a local
/// speech service switches speech off instead of using another one.
/// </summary>
[TestFixture]
public class SharedSpeechTests
{
    private static readonly string CloudModel = CloudSpeechModels.All[0].Id;

    private FakeSpeechSettingsRepository _own = null!;
    private FakeSharedContent _content = null!;

    [SetUp]
    public void SetUp()
    {
        _own = new FakeSpeechSettingsRepository
        {
            Stored = new SpeechSetting { Id = 1, Engine = SpeechEngine.None, ReplyVoice = "supertonic:M2", SpeechPauseMs = 2000 },
        };
        _content = new FakeSharedContent();
    }

    [Test]
    public async Task Without_shared_settings_the_own_row_applies()
    {
        var found = await Repository(TestSpeechTarget.Create()).FindAsync(CancellationToken.None);

        found.ShouldBeSameAs(_own.Stored);
    }

    [Test]
    public async Task Shared_settings_apply_and_leave_the_own_row_as_it_was()
    {
        Share(SpeechModelIds.Recognition);

        var found = await Repository(TestSpeechTarget.Create()).FindAsync(CancellationToken.None);

        found.ShouldNotBeNull();
        (found.Engine, found.ReplyVoice, found.SpeechPauseMs, found.Cleanup).ShouldBe((SpeechEngine.LocalStt, "supertonic:F1", 800, true));
        (_own.Stored!.Engine, _own.Stored.ReplyVoice, _own.Stored.SpeechPauseMs).ShouldBe((SpeechEngine.None, "supertonic:M2", 2000));
    }

    [Test]
    public async Task A_local_model_without_a_local_service_switches_speech_off()
    {
        Share(SpeechModelIds.Recognition);

        var found = await Repository(TestSpeechTarget.WithoutLocalStt()).FindAsync(CancellationToken.None);

        found!.Engine.ShouldBe(SpeechEngine.None);
    }

    [Test]
    public async Task A_cloud_model_does_not_need_a_local_service()
    {
        _own.Stored!.Engine = SpeechEngine.LocalStt;
        _own.Stored.RecognitionModel = CloudModel;
        Share(CloudModel);
        // The owner agreed to this provider at its host before.
        _content.Sections[AppLinkLocalSections.SpeechCloudConsent] = JsonSerializer.SerializeToUtf8Bytes(
            new[] { $"{SpeechCloudKinds.Recognition}\n{CloudSpeechModels.All[0].ServiceName}\ncloud.test" });

        var found = await Repository(TestSpeechTarget.WithoutLocalStt()).FindAsync(CancellationToken.None);

        (found!.Engine, found.RecognitionModel).ShouldBe((SpeechEngine.LocalStt, CloudModel));
    }

    [Test]
    public async Task The_voice_cannot_be_changed_while_shared()
    {
        Share(SpeechModelIds.Recognition);

        await Should.ThrowAsync<InvalidOperationException>(
            () => VoiceService().SetReplyVoiceAsync(SpeechVoiceIds.Default, CancellationToken.None));

        _own.SaveCount.ShouldBe(0);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Reading_aloud_is_this_devices_own_switch_also_while_shared(bool own)
    {
        _own.Stored = null;
        Share(SpeechModelIds.Recognition);

        await VoiceService().SetSpokenRepliesAsync(own, CancellationToken.None);

        var found = await Repository(TestSpeechTarget.Create()).FindAsync(CancellationToken.None);
        found!.SpokenReplies.ShouldBe(own);
        found.RecognitionModel.ShouldBe(SpeechModelIds.Recognition);
        _own.Stored!.Engine.ShouldBe(TestSpeechTarget.Create().Resolve(null).Engine);
    }

    private SpeechVoiceSettingsService VoiceService()
    {
        var target = TestSpeechTarget.Create();
        return new SpeechVoiceSettingsService(
            Repository(target), target, TimeProvider.System, new SharedSpeechReader(_content, target),
            new SpeechModelInstallTrigger());
    }

    [Test]
    public async Task What_the_source_offers_is_what_a_linked_app_accepts()
    {
        var bytes = await Source(TestSpeechTarget.Create()).ReadAsync(CancellationToken.None);

        new SpeechSectionConsumer(new SpeechModelInstallTrigger()).Accepts(bytes!).ShouldBeTrue();
        SharedSpeechReader.Parse(bytes)!.PauseMs.ShouldBe(2000);
    }

    [Test]
    public async Task A_source_without_a_local_service_shares_the_cloud_model_it_really_uses()
    {
        _own.Stored!.Engine = SpeechEngine.LocalStt;
        _own.Stored.RecognitionModel = CloudModel;

        var bytes = await Source(TestSpeechTarget.WithoutLocalStt()).ReadAsync(CancellationToken.None);

        SharedSpeechReader.Parse(bytes)!.RecognitionModel.ShouldBe(CloudModel);
    }

    [TestCase("""{"engine":9,"replyVoice":"supertonic:F1","recognitionModel":"x"}""")]
    [TestCase("""{"engine":1,"replyVoice":"other","recognitionModel":"x"}""")]
    [TestCase("""{"engine":1}""")]
    [TestCase("not json")]
    public void Anything_else_is_refused(string content) =>
        new SpeechSectionConsumer(new SpeechModelInstallTrigger()).Accepts(System.Text.Encoding.UTF8.GetBytes(content)).ShouldBeFalse();

    [Test]
    public async Task Shared_names_come_on_top_and_win_for_the_same_term()
    {
        _content.Sections[AppLinkProtocol.SpeechGlossarySection] =
            JsonSerializer.SerializeToUtf8Bytes(new[] { new SharedGlossaryEntry("Qwen", ["Quen"]) }, AppLinkJson.Options);
        SpeechGlossaryEntry[] own = [new() { Term = "qwen", Mishearings = ["Kwen"] }, new() { Term = "Ada", Mishearings = ["Aida"] }];

        var merged = await new SharedGlossaryReader(_content).MergeAsync(own, CancellationToken.None);

        merged.Select(entry => entry.Term).ShouldBe(["Qwen", "Ada"]);
        merged[0].Mishearings.ShouldBe(["Quen"]);
        own.Length.ShouldBe(2);
    }

    [TestCase("""[{"term":"","mishearings":[]}]""")]
    [TestCase("""[{"term":"Ada"}]""")]
    [TestCase("""[null]""")]
    [TestCase("""{"term":"Ada"}""")]
    public void A_name_list_that_breaks_the_limits_is_refused(string content) =>
        new SpeechGlossarySectionConsumer().Accepts(System.Text.Encoding.UTF8.GetBytes(content)).ShouldBeFalse();

    private SpeechSectionSource Source(LocalSpeechTarget target) =>
        new(_own, target, new CloudSpeechProviders(new FakeCloudSpeechProviderSource(CloudSpeechModels.All[0].ProviderId)));

    private void Share(string model) =>
        _content.Sections[AppLinkProtocol.SpeechSection] = JsonSerializer.SerializeToUtf8Bytes(
            new SharedSpeechSettings(SpeechEngine.LocalStt, true, "supertonic:F1", true, true, model, 800), AppLinkJson.Options);

    private SharedSpeechSettingsRepository Repository(LocalSpeechTarget target) =>
        new(_own, new SharedSpeechReader(_content, target), new SharedSpeechGate(
            target, new SpeechCloudConsents(_content, new FakeSharedSectionStore(_content)), new NoSpeechCorrectionModel(),
            new NoSpeechPostProcessModel(), Options.Create(new CogiArtCommonOptions()),
            new FakeCloudSpeechProviderSource(CloudSpeechModels.All[0].ProviderId) { Handler = new HttpClientHandler() }));
}
