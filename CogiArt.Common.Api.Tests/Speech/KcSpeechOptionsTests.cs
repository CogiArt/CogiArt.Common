// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// The configured addresses of the speech services: the default is where a start script starts Klacks.Stt; an address with the shape
/// of a service address is normalised with a trailing slash, whatever its host (this machine, a private network, a LAN name or the
/// internet: that decision belongs to the app); user info, a query, a fragment, other schemes and anything that is no absolute address
/// are refused (the app then does not start). The cleanup address follows the same shape and otherwise counts as not configured.
/// </summary>
[TestFixture]
public class KcSpeechOptionsTests
{
    [Test]
    public void The_default_is_the_address_the_start_script_starts_klacks_stt_at() =>
        new KcSpeechOptions().NormalizedLocalSttUrl.ShouldBe("http://127.0.0.1:5095/");

    [TestCase("http://127.0.0.1:5095", "http://127.0.0.1:5095/")]
    [TestCase(" http://localhost:5200 ", "http://localhost:5200/")]
    [TestCase("http://[::1]:5200/", "http://[::1]:5200/")]
    [TestCase("https://stt.example.org/base", "https://stt.example.org/base/")]
    [TestCase("http://192.168.1.20:5095/", "http://192.168.1.20:5095/")]
    [TestCase("http://10.0.0.5:5095", "http://10.0.0.5:5095/")]
    [TestCase("http://speech-stt:8000", "http://speech-stt:8000/")]
    [TestCase("http://stt.example.org/", "http://stt.example.org/")]
    public void An_address_of_any_host_is_normalised(string configured, string expected) =>
        new KcSpeechOptions { LocalSttUrl = configured }.NormalizedLocalSttUrl.ShouldBe(expected);

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("https://user:secret@stt.example.org/")]
    [TestCase("https://stt.example.org/?key=1")]
    [TestCase("https://stt.example.org/#part")]
    [TestCase("ftp://stt.example.org/")]
    [TestCase("stt.example.org")]
    [TestCase("not a url")]
    public void A_malformed_address_has_no_normalised_form(string configured) =>
        new KcSpeechOptions { LocalSttUrl = configured }.NormalizedLocalSttUrl.ShouldBeNull();

    [Test]
    public void The_internal_service_host_counts_only_with_a_key_and_as_a_single_lower_case_label()
    {
        new KcSpeechOptions { InternalServiceHost = "speech-stt", ApiKey = "k" }.IsInternalServiceHost("speech-stt").ShouldBeTrue();
        new KcSpeechOptions { InternalServiceHost = "speech-stt" }.IsInternalServiceHost("speech-stt").ShouldBeFalse();
        new KcSpeechOptions { InternalServiceHost = "Speech-Stt", ApiKey = "k" }.IsInternalServiceHost("speech-stt").ShouldBeFalse();
        new KcSpeechOptions { InternalServiceHost = "xn--stt-5qa", ApiKey = "k" }.IsInternalServiceHost("xn--stt-5qa").ShouldBeFalse();
        new KcSpeechOptions { InternalServiceHost = "speech-stt.example.org", ApiKey = "k" }.IsInternalServiceHost("speech-stt.example.org").ShouldBeFalse();
    }

    [TestCase("http://127.0.0.1:8090", "http://127.0.0.1:8090/")]
    [TestCase("http://192.168.1.20:8090/", "http://192.168.1.20:8090/")]
    [TestCase("https://10.0.0.5:8443/base", "https://10.0.0.5:8443/base/")]
    [TestCase("http://llama:8090/", "http://llama:8090/")]
    [TestCase("https://cleanup.example.org/", "https://cleanup.example.org/")]
    public void A_cleanup_address_is_used_normalised(string configured, string expected) =>
        new KcSpeechOptions { CleanupUrl = configured }.NormalizedCleanupUrl.ShouldBe(expected);

    [TestCase(null)]
    [TestCase("")]
    [TestCase("http://user:secret@127.0.0.1:8090/")]
    [TestCase("http://127.0.0.1:8090/?key=1")]
    [TestCase("ftp://127.0.0.1:8090/")]
    [TestCase("not a url")]
    public void A_malformed_cleanup_address_counts_as_not_configured(string? configured) =>
        new KcSpeechOptions { CleanupUrl = configured }.NormalizedCleanupUrl.ShouldBeNull();

    [Test]
    public void The_cleanup_has_no_address_and_the_measured_model_by_default_and_there_are_no_built_in_names()
    {
        var options = new KcSpeechOptions();

        options.NormalizedCleanupUrl.ShouldBeNull();
        options.CleanupModel.ShouldBe("openwhispr-text-edit-2b");
        options.BuiltInGlossary.ShouldBeEmpty();
    }

    [Test]
    public void An_invalid_address_stops_the_start_with_a_message_without_product_names()
    {
        KcSpeechOptions.InvalidAddressMessage.ShouldNotContain("Auditus", Case.Insensitive);
        KcSpeechOptions.InvalidAddressMessage.ShouldNotContain("Dictor", Case.Insensitive);
        KcSpeechOptions.InvalidAddressMessage.ShouldStartWith("Speech LocalSttUrl");
    }
}
