// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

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

    [TestCase("http://stt.example.org/", "api")]
    [TestCase("http://192.168.1.20:5095/", "install")]
    [TestCase("http://other-stt:8000/", "api")]
    [TestCase("http://speech-stt:8000/", "install")]
    public async Task A_key_over_plain_http_to_another_machine_stops_the_start(string address, string key)
    {
        await using var app = TestHost.Build(["de"], speech =>
        {
            speech.LocalSttUrl = address;
            speech.ApiKey = key == "api" ? "secret" : null;
            speech.InstallKey = key == "install" ? "admin-secret" : null;
            speech.InternalServiceHost = "speech-stt";
        }, null, new LogCapture());

        var exception = Should.Throw<OptionsValidationException>(() => app.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value);

        exception.Message.ShouldContain(KcSpeechOptions.KeyOverPlainHttpMessage);
    }

    [TestCase("http://127.0.0.1:5095/", "secret", false)]
    [TestCase("http://localhost:5095/", "secret", false)]
    [TestCase("http://[::1]:5095/", "secret", false)]
    [TestCase("https://stt.example.org/", "secret", false)]
    [TestCase("http://stt.example.org/", null, false)]
    [TestCase("http://stt.example.org/", "secret", true)]
    [TestCase("http://speech-stt:8000/", "secret", false)]
    public async Task A_key_over_https_to_this_machine_to_the_declared_internal_host_or_explicitly_allowed_starts(string address, string? key, bool allow)
    {
        await using var app = TestHost.Build(["de"], speech =>
        {
            speech.LocalSttUrl = address;
            speech.ApiKey = key;
            speech.InstallKey = key;
            speech.InternalServiceHost = "speech-stt";
            speech.AllowKeyOverPlainHttp = allow;
        }, null, new LogCapture());

        app.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Speech.LocalSttUrl.ShouldBe(address);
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

        host.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Speech.AdditionalModelIds.Count.ShouldBe(2);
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
