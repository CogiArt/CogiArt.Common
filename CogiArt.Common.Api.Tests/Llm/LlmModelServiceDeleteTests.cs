// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// Deleting a model (ported from the app's handler tests): the default model is refused, also when it became the default meanwhile.
/// </summary>
[TestFixture]
public class LlmModelServiceDeleteTests
{
    private const string ModelId = "chat";

    private ILlmSettingsRepository _repository = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<ILlmSettingsRepository>();
    }

    [Test]
    public async Task An_unknown_model_is_reported_and_nothing_is_removed()
    {
        _repository.FindModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns((LlmModelSetting?)null);

        (await Service().DeleteAsync(ModelId, CancellationToken.None)).ShouldBe(DeleteLlmModelResult.UnknownModel);
        await _repository.DidNotReceive().RemoveNonDefaultModelAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task The_default_model_is_refused_and_not_removed()
    {
        _repository.FindModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns(Model(isDefault: true));

        (await Service().DeleteAsync(ModelId, CancellationToken.None)).ShouldBe(DeleteLlmModelResult.IsDefault);
        await _repository.DidNotReceive().RemoveNonDefaultModelAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Another_model_is_removed()
    {
        _repository.FindModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns(Model(isDefault: false));
        _repository.RemoveNonDefaultModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns(true);

        (await Service().DeleteAsync(ModelId, CancellationToken.None)).ShouldBe(DeleteLlmModelResult.Deleted);
    }

    [Test]
    public async Task A_model_that_became_default_meanwhile_is_refused()
    {
        _repository.FindModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns(Model(isDefault: false), Model(isDefault: true));
        _repository.RemoveNonDefaultModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns(false);

        (await Service().DeleteAsync(ModelId, CancellationToken.None)).ShouldBe(DeleteLlmModelResult.IsDefault);
    }

    [Test]
    public async Task A_model_that_vanished_meanwhile_is_reported_as_unknown()
    {
        _repository.FindModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns(Model(isDefault: false), (LlmModelSetting?)null);
        _repository.RemoveNonDefaultModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns(false);

        (await Service().DeleteAsync(ModelId, CancellationToken.None)).ShouldBe(DeleteLlmModelResult.UnknownModel);
    }

    private static LlmModelSetting Model(bool isDefault) => new()
    {
        Id = Guid.NewGuid(), ModelId = ModelId, ModelName = ModelId, ApiModelId = ModelId, ProviderId = "ollama", IsEnabled = true,
        IsDefault = isDefault,
    };

    private LlmModelService Service(bool allowKeyOverPlainHttp = false)
    {
        var options = LlmFactoryBuilder.Options();
        options.Llm.AllowKeyOverPlainHttp = allowKeyOverPlainHttp;
        return new LlmModelService(_repository, new LlmEndpointPolicy(Options.Create(options)));
    }
}
