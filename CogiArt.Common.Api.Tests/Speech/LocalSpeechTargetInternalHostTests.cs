// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

[TestFixture]
public class LocalSpeechTargetInternalHostTests
{
    [Test]
    public void Spoken_replies_default_to_on_for_the_internal_speech_service_of_the_same_server()
    {
        var target = new LocalSpeechTarget(TestSpeechTarget.Options(new KcSpeechOptions
        {
            LocalSttUrl = "http://speech-stt:8000/", InternalServiceHost = "speech-stt", ApiKey = "k",
        }));

        target.Resolve(null).SpokenReplies.ShouldBeTrue();
    }

    [Test]
    public void Spoken_replies_default_to_off_for_a_remote_https_speech_service()
    {
        var target = new LocalSpeechTarget(TestSpeechTarget.Options(new KcSpeechOptions
        {
            LocalSttUrl = "https://stt.example.org/", InternalServiceHost = "speech-stt", ApiKey = "k",
        }));

        target.Resolve(null).SpokenReplies.ShouldBeFalse();
    }

    [Test]
    public void Spoken_replies_default_to_on_for_a_speech_service_on_this_machine() =>
        TestSpeechTarget.Create().Resolve(null).SpokenReplies.ShouldBeTrue();
}
