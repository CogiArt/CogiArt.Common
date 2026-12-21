// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Cleanup;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// The output cap of a correction or cleanup call is the smaller of the fixed cap of the step and twice the estimated tokens of the
/// transcript plus 32, and both steps send it.
/// </summary>
[TestFixture]
public class SpeechOutputTokenCapTests
{
    [Test]
    public void The_output_cap_is_the_smaller_of_the_fixed_cap_and_twice_the_input_plus_32()
    {
        SpeechOutputTokenCap.For(1024, new string('a', 30)).ShouldBe(52);
        SpeechOutputTokenCap.For(1024, new string('a', 3000)).ShouldBe(1024);
        SpeechOutputTokenCap.For(512, string.Empty).ShouldBe(32);
    }

    [Test]
    public void The_correction_and_the_cleanup_send_the_cap_of_their_transcript()
    {
        var transcript = new string('a', 30);

        SpeechCorrectionPrompt.Build("de", transcript, []).MaxOutputTokens.ShouldBe(52);
        SpeechCleanupPrompt.Build(KcSpeechOptions.DefaultCleanupModel, transcript, []).MaxTokens.ShouldBe(52);
        SpeechCorrectionPrompt.Build("de", new string('a', 3000), []).MaxOutputTokens.ShouldBe(SpeechCorrectionLimits.MaxOutputTokens);
        SpeechCleanupPrompt.Build(KcSpeechOptions.DefaultCleanupModel, new string('a', 3000), []).MaxTokens
            .ShouldBe(SpeechCleanupServiceLimits.MaxOutputTokens);
    }
}
