// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// Making a model the default (ported from the app's handler tests): only a usable model of an existing provider, by the app's endpoint switch.
/// </summary>
[TestFixture]
public class LlmModelServiceSetDefaultTests
{
    private const string ModelId = "chat";

    private ILlmSettingsRepository _repository = null!;
    private LlmProviderSetting _provider = null!;
    private LlmModelSetting _model = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<ILlmSettingsRepository>();
        _provider = new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = LlmProviderIds.DeepSeek, ProviderName = "DeepSeek",
            BaseUrl = "https://api.deepseek.com/v1/", RequiresApiKey = true, IsEnabled = true,
        };
        _model = new LlmModelSetting
        {
            Id = Guid.NewGuid(), ModelId = ModelId, ModelName = "Chat", ApiModelId = "deepseek-chat",
            ProviderId = LlmProviderIds.DeepSeek, IsEnabled = true,
        };
        _repository.FindModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns(_model);
        _repository.FindProviderAsync(LlmProviderIds.DeepSeek, Arg.Any<CancellationToken>()).Returns(_provider);
        _repository.SetDefaultModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns(true);
    }

    [Test]
    public async Task With_AllowKeyOverPlainHttp_a_model_of_a_keyed_lan_gateway_can_become_default()
    {
        _provider.BaseUrl = "http://192.168.1.30:4000/v1/";
        _provider.ProtectedApiKey = "protected";

        (await Service().SetDefaultAsync(ModelId, CancellationToken.None)).ShouldBe(SetDefaultLlmModelResult.ProviderNotReady);
        (await Service(allowKeyOverPlainHttp: true).SetDefaultAsync(ModelId, CancellationToken.None)).ShouldBe(SetDefaultLlmModelResult.Done);
    }

    [Test]
    public async Task A_model_of_a_provider_without_a_usable_key_cannot_become_default()
    {
        var result = await Service().SetDefaultAsync(ModelId, CancellationToken.None);

        result.ShouldBe(SetDefaultLlmModelResult.ProviderNotReady);
        await _repository.DidNotReceive().SetDefaultModelAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_disabled_model_of_a_ready_provider_cannot_become_default()
    {
        _provider.ProtectedApiKey = "protected";
        _model.IsEnabled = false;

        var result = await Service().SetDefaultAsync(ModelId, CancellationToken.None);

        result.ShouldBe(SetDefaultLlmModelResult.ProviderNotReady);
        await _repository.DidNotReceive().SetDefaultModelAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_model_whose_provider_row_is_missing_cannot_become_default()
    {
        _repository.FindProviderAsync(LlmProviderIds.DeepSeek, Arg.Any<CancellationToken>()).Returns((LlmProviderSetting?)null);

        var result = await Service().SetDefaultAsync(ModelId, CancellationToken.None);

        result.ShouldBe(SetDefaultLlmModelResult.ProviderNotReady);
        await _repository.DidNotReceive().SetDefaultModelAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_model_of_a_ready_provider_becomes_default()
    {
        _provider.ProtectedApiKey = "protected";

        var result = await Service().SetDefaultAsync(ModelId, CancellationToken.None);

        result.ShouldBe(SetDefaultLlmModelResult.Done);
        await _repository.Received(1).SetDefaultModelAsync(ModelId, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task An_unknown_model_is_reported_and_the_default_is_untouched()
    {
        var result = await Service().SetDefaultAsync("nonexistent", CancellationToken.None);

        result.ShouldBe(SetDefaultLlmModelResult.UnknownModel);
        await _repository.DidNotReceive().SetDefaultModelAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_model_that_disappears_before_the_switch_is_reported_as_unknown()
    {
        _provider.ProtectedApiKey = "protected";
        _repository.SetDefaultModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns(false);

        var result = await Service().SetDefaultAsync(ModelId, CancellationToken.None);

        result.ShouldBe(SetDefaultLlmModelResult.UnknownModel);
    }

    private LlmModelService Service(bool allowKeyOverPlainHttp = false)
    {
        var options = LlmFactoryBuilder.Options();
        options.Llm.AllowKeyOverPlainHttp = allowKeyOverPlainHttp;
        return new LlmModelService(_repository, new LlmEndpointPolicy(Options.Create(options)));
    }
}
