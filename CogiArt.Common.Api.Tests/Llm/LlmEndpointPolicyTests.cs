// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Settings;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// The endpoint rule as the services apply it: the library never refuses a keyless host in the LAN; by default a key never goes over
/// plain http to another machine, and an app that sets <c>AllowKeyOverPlainHttp</c> may store and use a keyed gateway in its LAN.
/// </summary>
[TestFixture]
public class LlmEndpointPolicyTests
{
    private const string LanOllama = "http://192.168.1.20:11434/v1/";
    private const string LanGateway = "http://192.168.1.30:4000/v1/";
    private const string StoredKey = "protected-value";

    [Test]
    public void Ollama_without_a_key_on_a_lan_address_is_usable()
    {
        var ollama = Provider(LanOllama, requiresApiKey: false, storedKey: null);

        Policy(allowKeyOverPlainHttp: false).IsUsable(ollama).ShouldBeTrue();
        Policy(allowKeyOverPlainHttp: true).IsUsable(ollama).ShouldBeTrue();
        Policy(allowKeyOverPlainHttp: false).IsUsable(Model(), ollama).ShouldBeTrue();
    }

    [Test]
    public void By_default_a_key_over_plain_http_to_a_lan_host_is_not_allowed()
    {
        var policy = Policy(allowKeyOverPlainHttp: false);

        policy.IsUsable(Provider(LanGateway, requiresApiKey: true, storedKey: StoredKey)).ShouldBeFalse();
        policy.IsAllowed(LanGateway, requiresApiKey: true, hasApiKey: true).ShouldBeFalse();
        policy.NormalizeBaseUrl("http://192.168.1.30:4000/v1", requiresApiKey: true, hasApiKey: true).ShouldBeNull();
        new LlmEndpointPolicy(Options.Create(new CogiArtCommonOptions())).IsAllowed(LanGateway, true, true).ShouldBeFalse();
    }

    [Test]
    public void With_AllowKeyOverPlainHttp_a_keyed_lan_gateway_over_plain_http_is_usable()
    {
        var policy = Policy(allowKeyOverPlainHttp: true);

        policy.IsUsable(Model(), Provider(LanGateway, requiresApiKey: true, storedKey: StoredKey)).ShouldBeTrue();
        policy.IsAllowed(LanGateway, requiresApiKey: false, hasApiKey: true).ShouldBeTrue();
        policy.NormalizeBaseUrl("http://192.168.1.30:4000/v1", requiresApiKey: true, hasApiKey: true).ShouldBe(LanGateway);
    }

    [TestCase("ftp://llm.example.org/v1/")]
    [TestCase("http://user:pass@192.168.1.30:4000/v1/")]
    [TestCase("/v1/")]
    public void The_switch_never_allows_another_scheme_user_info_or_a_relative_url(string baseUrl) =>
        Policy(allowKeyOverPlainHttp: true).IsAllowed(baseUrl, requiresApiKey: true, hasApiKey: true).ShouldBeFalse();

    [Test]
    public void A_keyed_provider_without_a_stored_key_stays_unusable_with_the_switch() =>
        Policy(allowKeyOverPlainHttp: true).IsUsable(Provider(LanGateway, requiresApiKey: true, storedKey: null)).ShouldBeFalse();

    private static LlmEndpointPolicy Policy(bool allowKeyOverPlainHttp) =>
        new(Options.Create(new CogiArtCommonOptions { Llm = new() { AllowKeyOverPlainHttp = allowKeyOverPlainHttp } }));

    private static LlmModelSetting Model() => new() { ModelId = "m", ApiModelId = "m", ProviderId = "p", IsEnabled = true };

    private static LlmProviderSetting Provider(string baseUrl, bool requiresApiKey, string? storedKey) => new()
    {
        ProviderId = "p", IsEnabled = true, BaseUrl = baseUrl, RequiresApiKey = requiresApiKey, ProtectedApiKey = storedKey,
    };
}