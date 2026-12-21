// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Tasks;
using CogiArt.Common.Api.LlmSpeech;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.LlmSpeech;

/// <summary>
/// The default correction model of an app that keeps its models in the library: the model of the task <c>speech-correction</c> when the
/// app declared it, otherwise the default model; none when no model is usable, so the correction is skipped. The call is one plain
/// request with temperature 0, the thinking off and no stream, and the text goes to the model unmasked.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LlmTaskSpeechCorrectionModelResolverTests
{
    private const string TaskApiModelId = "task-api-model";
    private const string DefaultApiModelId = "default-api-model";

    [Test]
    public async Task With_speech_correction_declared_the_task_model_corrects()
    {
        await TestDatabase.ResetAsync();
        var protector = LlmFactoryBuilder.Protector();
        await using (var seed = TestDatabase.CreateContext())
        {
            seed.Set<LlmProviderSetting>().Add(new LlmProviderSetting
            {
                Id = Guid.NewGuid(), ProviderId = "groq", ProviderName = "Groq", BaseUrl = "https://api.groq.com/openai/v1/",
                ProtectedApiKey = protector.Protect("groq-key"), RequiresApiKey = true, IsEnabled = true, Priority = 1,
            });
            await seed.SaveChangesAsync();
            var taskModel = Model("groq-task", TaskApiModelId, isDefault: false);
            seed.Set<LlmModelSetting>().AddRange(Model("groq-default", DefaultApiModelId, isDefault: true), taskModel);
            await seed.SaveChangesAsync();
            seed.Set<LlmTaskModel>().Add(new LlmTaskModel
            {
                TaskKey = LlmTaskKeys.SpeechCorrection, ModelSettingId = taskModel.Id, UpdatedUtc = DateTime.UtcNow,
            });
            await seed.SaveChangesAsync();
        }

        await using var services = new ServiceCollection().AddLlmTestServices().AddCogiArtCommonLlmHttpClients().BuildServiceProvider();
        await using var context = TestDatabase.CreateContext();
        var factory = LlmFactoryBuilder.Factory(services, context, protector, NullLogger<LlmProviderFactory>.Instance);
        var resolver = new LlmTaskSpeechCorrectionModelResolver(factory, Registry(LlmTaskKeys.SpeechCorrection));

        var model = (await resolver.ResolveAsync(CancellationToken.None)).ShouldNotBeNull();

        model.ModelId.ShouldBe(TaskApiModelId);
    }

    [Test]
    public async Task Without_the_task_declared_nothing_corrects_not_even_the_default_model()
    {
        var factory = Substitute.For<ILlmProviderFactory>();
        factory.ResolveDefaultAsync(Arg.Any<CancellationToken>()).Returns(new ConfiguredLlm(Substitute.For<ILLMProvider>(), DefaultApiModelId));
        var resolver = new LlmTaskSpeechCorrectionModelResolver(factory, Registry("writing"));

        (await resolver.ResolveAsync(CancellationToken.None)).ShouldBeNull();

        await factory.DidNotReceiveWithAnyArgs().ResolveDefaultAsync(default);
        await factory.DidNotReceiveWithAnyArgs().ResolveForTaskAsync(default!, default);
    }

    [TestCase("unset")]
    [TestCase("chosen then disabled")]
    [TestCase("chosen then deleted")]
    public async Task With_a_usable_default_model_but_no_usable_model_of_its_own_the_correction_is_skipped(string state)
    {
        await TestDatabase.ResetAsync();
        var protector = LlmFactoryBuilder.Protector();
        await using (var seed = TestDatabase.CreateContext())
        {
            seed.Set<LlmProviderSetting>().Add(new LlmProviderSetting
            {
                Id = Guid.NewGuid(), ProviderId = "groq", ProviderName = "Groq", BaseUrl = "https://api.groq.com/openai/v1/",
                ProtectedApiKey = protector.Protect("groq-key"), RequiresApiKey = true, IsEnabled = true, Priority = 1,
            });
            await seed.SaveChangesAsync();
            var taskModel = Model("groq-task", TaskApiModelId, isDefault: false);
            seed.Set<LlmModelSetting>().AddRange(Model("groq-default", DefaultApiModelId, isDefault: true), taskModel);
            await seed.SaveChangesAsync();
            if (state != "unset")
            {
                seed.Set<LlmTaskModel>().Add(new LlmTaskModel
                {
                    TaskKey = LlmTaskKeys.SpeechCorrection, ModelSettingId = taskModel.Id, UpdatedUtc = DateTime.UtcNow,
                });
                await seed.SaveChangesAsync();
                if (state == "chosen then disabled")
                {
                    taskModel.IsEnabled = false;
                }
                else
                {
                    seed.Remove(taskModel);
                }

                await seed.SaveChangesAsync();
            }
        }

        await using var services = new ServiceCollection().AddLlmTestServices().AddCogiArtCommonLlmHttpClients().BuildServiceProvider();
        await using var context = TestDatabase.CreateContext();
        var factory = LlmFactoryBuilder.Factory(services, context, protector, NullLogger<LlmProviderFactory>.Instance);
        (await factory.ResolveDefaultAsync(CancellationToken.None)).ShouldNotBeNull();

        (await new LlmTaskSpeechCorrectionModelResolver(factory, Registry(LlmTaskKeys.SpeechCorrection)).ResolveAsync(CancellationToken.None))
            .ShouldBeNull();
    }

    [Test]
    public async Task With_the_task_declared_the_factory_is_asked_for_that_task()
    {
        var factory = Substitute.For<ILlmProviderFactory>();
        factory.ResolveForTaskAsync(LlmTaskKeys.SpeechCorrection, Arg.Any<CancellationToken>())
            .Returns(new ConfiguredLlm(Substitute.For<ILLMProvider>(), TaskApiModelId));
        var resolver = new LlmTaskSpeechCorrectionModelResolver(factory, Registry(LlmTaskKeys.SpeechCorrection));

        (await resolver.ResolveAsync(CancellationToken.None)).ShouldNotBeNull().ModelId.ShouldBe(TaskApiModelId);
        await factory.DidNotReceiveWithAnyArgs().ResolveDefaultAsync(default);
    }

    [TestCase(LlmTaskKeys.SpeechCorrection)]
    [TestCase("writing")]
    public async Task Without_a_usable_model_the_correction_is_skipped(string declaredTask)
    {
        var factory = Substitute.For<ILlmProviderFactory>();
        factory.ResolveDefaultAsync(Arg.Any<CancellationToken>()).Returns((ConfiguredLlm?)null);
        factory.ResolveForTaskAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((ConfiguredLlm?)null);

        (await new LlmTaskSpeechCorrectionModelResolver(factory, Registry(declaredTask)).ResolveAsync(CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task The_correction_call_has_temperature_zero_thinking_off_and_no_stream()
    {
        var provider = Substitute.For<ILLMProvider>();
        LLMProviderRequest? sent = null;
        provider.ProcessAsync(Arg.Do<LLMProviderRequest>(request => sent = request), Arg.Any<CancellationToken>())
            .Returns(new LLMProviderResponse { Content = "fixed", Usage = new LLMUsage { InputTokens = 12, OutputTokens = 3 }, ReasoningTokens = 2 });
        var model = new LlmSpeechCorrectionModel(new ConfiguredLlm(provider, TaskApiModelId));

        var answer = await model.CompleteAsync(
            new SpeechCorrectionRequest("system", "message", SpeechCorrectionLimits.Temperature, 77), CancellationToken.None);

        sent.ShouldNotBeNull().ShouldSatisfyAllConditions(
            request => request.Temperature.ShouldBe(0),
            request => request.ThinkingBudgetTokens.ShouldBe(ThinkingBudgetConstants.Disabled),
            request => request.Stream.ShouldBeFalse(),
            request => request.MaxTokens.ShouldBe(77),
            request => request.ModelId.ShouldBe(TaskApiModelId),
            request => request.SystemPrompt.ShouldBe("system"),
            request => request.Message.ShouldBe("message"),
            request => request.AvailableFunctions.ShouldBeEmpty());
        answer.ShouldBe(new SpeechCorrectionAnswer(true, "fixed", false, false, 12, 5));
        await provider.Received(1).ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_failed_call_answers_no_content_and_marks_a_cut_or_thinking_only_answer()
    {
        var provider = Substitute.For<ILLMProvider>();
        provider.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>()).Returns(
            new LLMProviderResponse { Success = false, Content = "provider words", Error = "provider words" },
            new LLMProviderResponse { Content = string.Empty, ReasoningWithoutContent = true, OutputTruncated = true });
        var model = new LlmSpeechCorrectionModel(new ConfiguredLlm(provider, TaskApiModelId));
        var request = new SpeechCorrectionRequest("system", "message", SpeechCorrectionLimits.Temperature, 10);

        (await model.CompleteAsync(request, CancellationToken.None)).ShouldBe(new SpeechCorrectionAnswer(false, null, false, false, 0, 0));
        (await model.CompleteAsync(request, CancellationToken.None)).ShouldBe(new SpeechCorrectionAnswer(true, string.Empty, true, true, 0, 0));
    }

    [Test]
    public void The_text_goes_to_the_model_unmasked()
    {
        var model = new LlmSpeechCorrectionModel(new ConfiguredLlm(Substitute.For<ILLMProvider>(), TaskApiModelId));

        model.MasksText.ShouldBeFalse();
        model.Mask("Anna Muster").ShouldBe("Anna Muster");
        model.MayCarry("Anna").ShouldBeTrue();
        model.HasLeftover("anything").ShouldBeFalse();
    }

    private static LlmTaskRegistry Registry(params string[] taskKeys) => new(Options.Create(new CogiArtCommonOptions
    {
        Llm = new KcLlmOptions { Tasks = [.. taskKeys.Select(key => new KcLlmTask(key, $"llm.task.{key}"))] },
    }));

    private static LlmModelSetting Model(string modelId, string apiModelId, bool isDefault) => new()
    {
        Id = Guid.NewGuid(), ModelId = modelId, ModelName = modelId, ApiModelId = apiModelId, ProviderId = "groq",
        IsEnabled = true, IsDefault = isDefault,
    };
}
