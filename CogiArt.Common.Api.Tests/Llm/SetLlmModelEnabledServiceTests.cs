// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// The owner's switch of a model and the model list: one statement switches the model and makes it the owner's; the default model
/// cannot be switched off; an unknown model is reported as such.
/// </summary>
[TestFixture]
public class SetLlmModelEnabledServiceTests
{
    private const string ModelId = "chat";

    private ILlmSettingsRepository _repository = null!;

    [SetUp]
    public void SetUp() => _repository = Substitute.For<ILlmSettingsRepository>();

    [TestCase(true)]
    [TestCase(false)]
    public async Task The_owner_switches_a_model_on_or_off(bool isEnabled)
    {
        _repository.SetModelEnabledByOwnerAsync(ModelId, isEnabled, Arg.Any<CancellationToken>()).Returns(true);

        (await Service().SetEnabledAsync(ModelId, isEnabled, CancellationToken.None)).ShouldBe(SetLlmModelEnabledResult.Done);
        await _repository.Received(1).SetModelEnabledByOwnerAsync(ModelId, isEnabled, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Switching_an_unknown_model_is_reported_as_unknown()
    {
        _repository.SetModelEnabledByOwnerAsync(ModelId, false, Arg.Any<CancellationToken>()).Returns(false);
        _repository.FindModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns((LlmModelSetting?)null);

        (await Service().SetEnabledAsync(ModelId, false, CancellationToken.None)).ShouldBe(SetLlmModelEnabledResult.UnknownModel);
    }

    [Test]
    public async Task The_default_model_cannot_be_switched_off()
    {
        _repository.SetModelEnabledByOwnerAsync(ModelId, false, Arg.Any<CancellationToken>()).Returns(false);
        _repository.FindModelAsync(ModelId, Arg.Any<CancellationToken>())
            .Returns(new LlmModelSetting { ModelId = ModelId, ProviderId = LlmProviderIds.DeepSeek, IsDefault = true, IsEnabled = true });

        (await Service().SetEnabledAsync(ModelId, false, CancellationToken.None)).ShouldBe(SetLlmModelEnabledResult.IsDefault);
    }

    [Test]
    public async Task The_list_carries_every_model_with_its_flags()
    {
        _repository.ListModelsAsync(Arg.Any<CancellationToken>()).Returns(
        [
            new LlmModelSetting
            {
                Id = Guid.NewGuid(), ModelId = ModelId, ModelName = "Chat", ApiModelId = "deepseek-chat", ProviderId = LlmProviderIds.DeepSeek,
                IsEnabled = true, IsDefault = true,
            },
        ]);

        var list = await Service().ListAsync(CancellationToken.None);

        var summary = list.ShouldHaveSingleItem();
        summary.ShouldBe(new LlmModelSummary(ModelId, "Chat", "deepseek-chat", LlmProviderIds.DeepSeek, true, true) { Id = summary.Id });
    }

    private LlmModelService Service() =>
        new(_repository, new LlmEndpointPolicy(Options.Create(LlmFactoryBuilder.Options())));
}
