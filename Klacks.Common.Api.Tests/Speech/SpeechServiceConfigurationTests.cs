// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Common.Api.Speech.Settings;
using Klacks.Common.Api.Speech;
using Klacks.Common.Api.Tests.Api;
using Klacks.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Common.Api.Tests.Speech;

/// <summary>
/// The address of the local speech service comes from the app and is checked when the app starts: a malformed address stops the
/// start, so audio can never go to an address the library cannot call safely; any well-formed one, a private network included, is
/// used in its normalised form.
/// </summary>
[TestFixture]
public class SpeechServiceConfigurationTests
{
    [TestCase("https://user:secret@stt.example.org/")]
    [TestCase("https://stt.example.org/?key=1")]
    [TestCase("ftp://stt.example.org/")]
    [TestCase("not an address")]
    public async Task A_malformed_address_stops_the_start(string address)
    {
        await using var app = TestHost.Build(["de"], speech => speech.LocalSttUrl = address, null, new LogCapture());

        var exception = await Should.ThrowAsync<OptionsValidationException>(() => app.StartAsync());

        exception.Message.ShouldContain(KcSpeechOptions.InvalidAddressMessage);
    }

    [TestCase("Parakeet")]
    [TestCase("a/b")]
    [TestCase("")]
    [TestCase(" ribbon-1-int8")]
    [TestCase(SpeechModelIds.CloudGroq)]
    public async Task An_additional_model_id_that_is_no_local_model_id_stops_the_start(string id)
    {
        await using var app = TestHost.Build(["de"], speech => speech.AdditionalModelIds = [SpeechModelIds.Ribbon, id], null, new LogCapture());

        var exception = await Should.ThrowAsync<OptionsValidationException>(() => app.StartAsync());

        exception.Message.ShouldContain(KcSpeechOptions.InvalidAdditionalModelIdMessage);
    }

    [Test]
    public async Task Local_model_ids_are_accepted_as_additional_models()
    {
        await using var host = await TestHost.StartSpeechAsync(speech => speech.AdditionalModelIds = [SpeechModelIds.Ribbon, "whisper.large_v3-int8"]);

        host.Services.GetRequiredService<IOptions<KlacksCommonOptions>>().Value.Speech.AdditionalModelIds.Count.ShouldBe(2);
    }

    [Test]
    public void The_local_models_of_the_library_are_valid_additional_ids() =>
        KcSpeechOptions.AreAdditionalModelIdsValid(SpeechModelIds.All).ShouldBeTrue();

    [TestCase("http://127.0.0.1:5297", "http://127.0.0.1:5297/")]
    [TestCase("http://192.168.1.20:5095", "http://192.168.1.20:5095/")]
    public async Task A_well_formed_address_is_used_normalised(string address, string expected)
    {
        await using var host = await TestHost.StartSpeechAsync(speech => speech.LocalSttUrl = address);

        host.Services.GetRequiredService<LocalSpeechTarget>().Address.ShouldBe(expected);
    }
}
