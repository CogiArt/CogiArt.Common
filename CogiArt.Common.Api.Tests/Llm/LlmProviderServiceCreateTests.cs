// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// Adding a provider (ported from the app's create handler tests): cleaned name, encrypted key, normalised endpoint, the switch for a
/// key, and the report of an endpoint of its own.
/// </summary>
[TestFixture]
public class LlmProviderServiceCreateTests
{
    private const string ApiKey = "llm-create-key-3c9a";
    private const string ProviderId = "groq";
    private const string BaseUrl = "https://api.groq.com/openai/v1";
    private const string LanGateway = "http://192.168.1.30:4000/v1/";

    private ILlmSettingsRepository _repository = null!;
    private ISecretProtector _protector = null!;
    private LlmProviderService _service = null!;
    private LlmProviderSetting? _added;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<ILlmSettingsRepository>();
        _repository.TryAddProviderAsync(Arg.Do<LlmProviderSetting>(provider => _added = provider), Arg.Any<CancellationToken>())
            .Returns(true);
        _protector = LlmFactoryBuilder.Protector();
        _service = Service(allowKeyOverPlainHttp: false);
        _added = null;
    }

    [Test]
    public async Task A_provider_the_owner_adds_starts_without_an_older_rest()
    {
        _rest.ClearReceivedCalls();

        await Service(allowKeyOverPlainHttp: false).CreateAsync(
            new LlmProviderCreateInput { ProviderId = "own", ProviderName = "Own", BaseUrl = "https://own.example.com/v1/", ApiKey = "key" },
            CancellationToken.None);

        await _rest.Received(1).ForgetAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_provider_with_an_endpoint_of_its_own_is_reported_as_an_endpoint_change_and_one_without_is_not()
    {
        var own = await _service.CreateAsync(NewInput(), CancellationToken.None);
        var known = NewInput();
        known.BaseUrl = null;
        var withoutEndpoint = await _service.CreateAsync(known, CancellationToken.None);

        own.ShouldBe(new LlmProviderWriteOutcome<CreateLlmProviderResult>(CreateLlmProviderResult.Created, true));
        withoutEndpoint.ShouldBe(new LlmProviderWriteOutcome<CreateLlmProviderResult>(CreateLlmProviderResult.Created, false));
    }

    [Test]
    public async Task A_refused_or_duplicate_provider_reports_no_endpoint_change()
    {
        _repository.TryAddProviderAsync(Arg.Any<LlmProviderSetting>(), Arg.Any<CancellationToken>()).Returns(false);

        var duplicate = await _service.CreateAsync(NewInput(), CancellationToken.None);

        duplicate.ShouldBe(new LlmProviderWriteOutcome<CreateLlmProviderResult>(CreateLlmProviderResult.DuplicateProviderId, false));
    }

    [Test]
    public async Task By_default_a_key_over_plain_http_to_a_lan_gateway_is_refused()
    {
        var input = NewInput();
        input.BaseUrl = LanGateway;

        (await Create(input)).ShouldBe(CreateLlmProviderResult.InvalidBaseUrl);
        _added.ShouldBeNull();
    }

    [Test]
    public async Task With_AllowKeyOverPlainHttp_a_keyed_lan_gateway_over_plain_http_is_stored_with_its_key()
    {
        _service = Service(allowKeyOverPlainHttp: true);
        var input = NewInput();
        input.BaseUrl = LanGateway;

        (await Create(input)).ShouldBe(CreateLlmProviderResult.Created);
        var added = _added.ShouldNotBeNull();
        added.BaseUrl.ShouldBe(LanGateway);
        _protector.Unprotect(added.ProtectedApiKey!).ShouldBe(ApiKey);
    }

    [Test]
    public async Task A_new_provider_is_stored_with_its_encrypted_key_and_a_normalised_endpoint()
    {
        var result = await Create(NewInput());

        result.ShouldBe(CreateLlmProviderResult.Created);
        var added = _added.ShouldNotBeNull();
        (added.ProviderId, added.ProviderName, added.BaseUrl, added.ApiVersion, added.RequiresApiKey, added.IsEnabled, added.Priority)
            .ShouldBe((ProviderId, "Groq", BaseUrl + "/", "v1", true, true, 7));
        added.ProtectedApiKey.ShouldNotBeNull().ShouldNotContain(ApiKey);
        _protector.Unprotect(added.ProtectedApiKey).ShouldBe(ApiKey);
    }

    [Test]
    public async Task A_blank_key_stores_no_key()
    {
        var input = NewInput();
        input.ApiKey = "   ";

        await Create(input);

        _added.ShouldNotBeNull().ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task An_empty_api_version_stores_none()
    {
        var input = NewInput();
        input.ApiVersion = string.Empty;

        await Create(input);

        _added.ShouldNotBeNull().ApiVersion.ShouldBeNull();
    }

    [Test]
    public async Task The_name_is_cleaned_of_control_and_format_characters()
    {
        var input = NewInput();
        input.ProviderName = " Gr\u202eo\u0007q ";

        await Create(input);

        _added.ShouldNotBeNull().ProviderName.ShouldBe("Groq");
    }

    [Test]
    public async Task A_name_that_is_empty_after_cleaning_is_refused_and_nothing_is_stored()
    {
        var input = NewInput();
        input.ProviderName = "\u202e\u200b";

        var result = await Create(input);

        result.ShouldBe(CreateLlmProviderResult.InvalidProviderName);
        await _repository.DidNotReceive().TryAddProviderAsync(Arg.Any<LlmProviderSetting>(), Arg.Any<CancellationToken>());
    }

    [TestCase("http://llm.example.org/v1/")]
    [TestCase("https://llm.example.org/v1/#x")]
    public async Task An_endpoint_the_rule_refuses_is_reported_and_nothing_is_stored(string baseUrl)
    {
        var input = NewInput();
        input.BaseUrl = baseUrl;

        var result = await Create(input);

        result.ShouldBe(CreateLlmProviderResult.InvalidBaseUrl);
        await _repository.DidNotReceive().TryAddProviderAsync(Arg.Any<LlmProviderSetting>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_provider_that_needs_no_key_stores_no_key_and_may_use_plain_http_in_the_home_network()
    {
        var input = NewInput();
        input.RequiresApiKey = false;
        input.BaseUrl = "http://192.168.1.20:11434/v1";

        var result = await Create(input);

        result.ShouldBe(CreateLlmProviderResult.Created);
        var added = _added.ShouldNotBeNull();
        added.ProtectedApiKey.ShouldBeNull();
        added.BaseUrl.ShouldBe("http://192.168.1.20:11434/v1/");
    }

    [Test]
    public async Task A_provider_without_an_endpoint_is_stored_without_one()
    {
        var input = NewInput();
        input.BaseUrl = null;

        var result = await Create(input);

        result.ShouldBe(CreateLlmProviderResult.Created);
        _added.ShouldNotBeNull().BaseUrl.ShouldBeNull();
    }

    [Test]
    public async Task An_id_the_repository_refuses_as_taken_is_reported_as_a_duplicate()
    {
        _repository.TryAddProviderAsync(Arg.Any<LlmProviderSetting>(), Arg.Any<CancellationToken>()).Returns(false);

        var result = await Create(NewInput());

        result.ShouldBe(CreateLlmProviderResult.DuplicateProviderId);
    }

    [Test]
    public async Task A_new_provider_with_a_key_is_switched_on_and_one_without_a_key_keeps_the_switch_as_sent()
    {
        var withKey = NewInput();
        withKey.IsEnabled = false;
        await Create(withKey);
        _added.ShouldNotBeNull().IsEnabled.ShouldBeTrue();

        var withoutKey = NewInput();
        withoutKey.ApiKey = null;
        withoutKey.IsEnabled = false;
        await Create(withoutKey);
        _added.ShouldNotBeNull().IsEnabled.ShouldBeFalse();
    }

    private static LlmProviderCreateInput NewInput() => new()
    {
        ProviderId = ProviderId,
        ProviderName = "Groq",
        ApiKey = $"  {ApiKey}  ",
        RequiresApiKey = true,
        BaseUrl = BaseUrl,
        ApiVersion = "v1",
        IsEnabled = true,
        Priority = 7,
    };

    private async Task<CreateLlmProviderResult> Create(LlmProviderCreateInput input) =>
        (await _service.CreateAsync(input, CancellationToken.None)).Result;

    private readonly ILlmProviderRest _rest = Substitute.For<ILlmProviderRest>();

    private LlmProviderService Service(bool allowKeyOverPlainHttp)
    {
        var options = LlmFactoryBuilder.Options();
        options.Llm.AllowKeyOverPlainHttp = allowKeyOverPlainHttp;
        var policy = new LlmEndpointPolicy(Options.Create(options));
        return new LlmProviderService(
            _repository, _protector, policy,
            new LlmModelUsability(policy, _protector, new UnreadableKeyLog(), Microsoft.Extensions.Logging.Abstractions.NullLogger<LlmModelUsability>.Instance),  _rest);
    }
}
