// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// Adding a model (ported from the app's handler tests): stored enabled and not default with trimmed ids, a duplicate or an unknown provider is refused.
/// </summary>
[TestFixture]
public class LlmModelServiceAddTests
{
    private const string ModelId = "chat";

    private ILlmSettingsRepository _repository = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<ILlmSettingsRepository>();
        _repository.FindProviderAsync(LlmProviderIds.DeepSeek, Arg.Any<CancellationToken>())
            .Returns(new LlmProviderSetting { ProviderId = LlmProviderIds.DeepSeek });
    }

    [Test]
    public async Task A_new_model_is_stored_enabled_and_not_default_with_trimmed_ids()
    {
        LlmModelSetting? stored = null;
        await _repository.AddModelAsync(Arg.Do<LlmModelSetting>(model => stored = model), Arg.Any<CancellationToken>());

        var result = await Service().AddAsync(NewInput($" {ModelId} "), CancellationToken.None);

        result.ShouldBe(AddLlmModelResult.Added);
        stored.ShouldNotBeNull();
        stored.ModelId.ShouldBe(ModelId);
        stored.IsEnabled.ShouldBeTrue();
        stored.IsDefault.ShouldBeFalse();
    }

    [Test]
    public async Task A_duplicate_is_detected_on_the_trimmed_id()
    {
        _repository.FindModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns(new LlmModelSetting { ModelId = ModelId });

        var result = await Service().AddAsync(NewInput($" {ModelId} "), CancellationToken.None);

        result.ShouldBe(AddLlmModelResult.DuplicateModelId);
        await _repository.DidNotReceive().AddModelAsync(Arg.Any<LlmModelSetting>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task An_unknown_provider_is_reported()
    {
        var input = NewInput(ModelId);
        input.ProviderId = "nonexistent";

        var result = await Service().AddAsync(input, CancellationToken.None);

        result.ShouldBe(AddLlmModelResult.UnknownProvider);
        await _repository.DidNotReceive().AddModelAsync(Arg.Any<LlmModelSetting>(), Arg.Any<CancellationToken>());
    }

    private static LlmModelInput NewInput(string modelId) => new()
    {
        ModelId = modelId, ModelName = "Chat", ApiModelId = "deepseek-chat", ProviderId = LlmProviderIds.DeepSeek,
    };

    private LlmModelService Service(bool allowKeyOverPlainHttp = false)
    {
        var options = LlmFactoryBuilder.Options();
        options.Llm.AllowKeyOverPlainHttp = allowKeyOverPlainHttp;
        return new LlmModelService(_repository, new LlmEndpointPolicy(Options.Create(options)));
    }
}
