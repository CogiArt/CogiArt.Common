// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Shared;
using CogiArt.Common.Api.Speech.Voice;
using CogiArt.Common.Api.Tests.Testing;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// The two narrow writes an app's assistant skills call: each changes exactly its own column, returns the effective value before the
/// change, never touches the engine; a voice outside the list is refused without writing; without a stored row only the engine and the
/// new value are stored, the other value stays unset.
/// </summary>
[TestFixture]
public class SpeechVoiceSettingsServiceTests
{
    private static readonly DateTime Now = new(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc);

    private FakeSpeechSettingsRepository _speech = null!;
    private SpeechVoiceSettingsService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _speech = new FakeSpeechSettingsRepository();
        _service = new SpeechVoiceSettingsService(
            _speech, TestSpeechTarget.Create(), new ManualTimeProvider(new DateTimeOffset(Now)),
            new SharedSpeechReader(new NoAppLinkSharedContent(), TestSpeechTarget.Create()), new SpeechModelInstallTrigger());
    }

    [Test]
    public async Task Set_spoken_replies_never_changes_engine_or_voice()
    {
        _speech.Stored = StoredSpeech();

        var before = await _service.SetSpokenRepliesAsync(false, CancellationToken.None);

        before.ShouldBeTrue();
        _speech.Stored.SpokenReplies.ShouldBe(false);
        _speech.Stored.Engine.ShouldBe(SpeechEngine.None);
        _speech.Stored.ReplyVoice.ShouldBe("supertonic:M2");
        _speech.Stored.UpdatedUtc.ShouldBe(Now);
    }

    [Test]
    public async Task Set_voice_never_changes_engine_or_switch()
    {
        _speech.Stored = StoredSpeech();

        var before = await _service.SetReplyVoiceAsync("supertonic:F3", CancellationToken.None);

        before.ShouldBe("supertonic:M2");
        _speech.Stored.ReplyVoice.ShouldBe("supertonic:F3");
        _speech.Stored.Engine.ShouldBe(SpeechEngine.None);
        _speech.Stored.SpokenReplies.ShouldBe(true);
    }

    [Test]
    public async Task Without_a_stored_row_only_the_engine_and_the_new_value_are_stored()
    {
        var before = await _service.SetReplyVoiceAsync("supertonic:F3", CancellationToken.None);

        before.ShouldBe(SpeechVoiceIds.Default);
        _speech.Stored.ShouldNotBeNull();
        _speech.Stored.ReplyVoice.ShouldBe("supertonic:F3");
        _speech.Stored.SpokenReplies.ShouldBeNull();
        _speech.Stored.Engine.ShouldBe(SpeechEngine.LocalStt);
    }

    [Test]
    public async Task Without_a_stored_row_the_switch_alone_is_stored_with_the_engine()
    {
        var before = await _service.SetSpokenRepliesAsync(false, CancellationToken.None);

        before.ShouldBeTrue();
        _speech.Stored.ShouldNotBeNull();
        _speech.Stored.SpokenReplies.ShouldBe(false);
        _speech.Stored.ReplyVoice.ShouldBeNull();
        _speech.Stored.Engine.ShouldBe(SpeechEngine.LocalStt);
    }

    [Test]
    public async Task Set_voice_refuses_a_voice_outside_the_list()
    {
        _speech.Stored = StoredSpeech();

        var refusal = await Should.ThrowAsync<ArgumentException>(() => _service.SetReplyVoiceAsync("supertonic:F9", CancellationToken.None));

        refusal.Message.ShouldStartWith("The voice is not one of the offered voices.");
        _speech.SaveCount.ShouldBe(0);
        _speech.Stored.ReplyVoice.ShouldBe("supertonic:M2");
    }

    private static SpeechSetting StoredSpeech() => new()
    {
        Id = SpeechFieldLimits.SingleRowId,
        Engine = SpeechEngine.None,
        SpokenReplies = true,
        ReplyVoice = "supertonic:M2",
        UpdatedUtc = Now.AddDays(-1),
    };
}
