// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// The key of the speech service: with a configured key every request of the speech client carries it as a bearer token (surrounding
/// spaces removed); without one no Authorization header is sent. An http address on a private network is accepted: the library leaves
/// that decision to the app.
/// </summary>
[TestFixture]
public class LocalSttApiKeyHandlerTests
{
    private const string ServiceUrl = "http://127.0.0.1:5095/health";
    private const string Key = "stt-key-1a2b3c";

    [Test]
    public async Task A_configured_key_is_sent_as_a_bearer_token()
    {
        var seen = await SendAsync(new KcSpeechOptions { ApiKey = " " + Key + " " });

        seen.Headers.Authorization.ShouldNotBeNull();
        seen.Headers.Authorization!.Scheme.ShouldBe("Bearer");
        seen.Headers.Authorization.Parameter.ShouldBe(Key);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public async Task Without_a_key_no_authorization_is_sent(string? key)
    {
        var seen = await SendAsync(new KcSpeechOptions { ApiKey = key });

        seen.Headers.Authorization.ShouldBeNull();
    }

    [TestCase("http://stt:5095/")]
    [TestCase("http://10.0.0.5:5095/")]
    public void An_http_address_of_another_machine_is_left_to_the_app(string url)
    {
        new KcSpeechOptions { LocalSttUrl = url, ApiKey = Key }.NormalizedLocalSttUrl.ShouldBe(url);
    }

    private static async Task<HttpRequestMessage> SendAsync(KcSpeechOptions options)
    {
        var inner = new RecordingHttpHandler();
        using var handler = new LocalSttApiKeyHandler(TestSpeechTarget.Options(options)) { InnerHandler = inner };
        using var invoker = new HttpMessageInvoker(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, ServiceUrl);

        await invoker.SendAsync(request, CancellationToken.None);
        return inner.Seen!;
    }
}
