// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// The LLM options are checked when the app starts: every declared task key is kebab-case, at most 50 characters and declared once,
/// and the app must name the purpose its stored keys are protected under.
/// </summary>
[TestFixture]
public class KcLlmOptionsTests
{
    private const string Purpose = "CogiArt.Common.Tests.Secrets.v1";

    [TestCase("Speech-Correction")]
    [TestCase("speech_correction")]
    [TestCase("-x")]
    [TestCase("x-")]
    [TestCase("a--b")]
    [TestCase("")]
    public void A_malformed_task_key_stops_the_start(string key) =>
        StartFails(options => options.Tasks = [new KcLlmTask(key, "label")]).ShouldContain(KcLlmOptions.InvalidTaskMessage);

    [Test]
    public void A_task_key_over_50_characters_stops_the_start() =>
        StartFails(options => options.Tasks = [new KcLlmTask(new string('a', 51), "label")]).ShouldContain(KcLlmOptions.InvalidTaskMessage);

    [Test]
    public void A_task_key_of_50_characters_passes() =>
        Value(options => options.Tasks = [new KcLlmTask(new string('a', 50), "label")]).Llm.Tasks.Count.ShouldBe(1);

    [Test]
    public void A_duplicate_task_key_stops_the_start() =>
        StartFails(options => options.Tasks = [new KcLlmTask("writing", "a"), new KcLlmTask("writing", "b")])
            .ShouldContain(KcLlmOptions.InvalidTaskMessage);

    [Test]
    public void Writing_and_speech_correction_pass()
    {
        var value = Value(options => options.Tasks =
            [new KcLlmTask("writing", "ai-settings.task.label.writing"), new KcLlmTask(LlmTaskKeys.SpeechCorrection, "x")]);

        value.Llm.Tasks.Select(task => task.Key).ShouldBe(["writing", "speech-correction"]);
    }

    [Test]
    public void No_task_passes() => Value(_ => { }).Llm.Tasks.ShouldBeEmpty();

    [Test]
    public void The_speech_correction_key_is_kebab_case() => LlmTaskKeys.SpeechCorrection.ShouldBe("speech-correction");

    [TestCase("")]
    [TestCase("   ")]
    public void An_empty_secret_purpose_stops_the_start(string purpose) =>
        StartFails(options => options.SecretPurpose = purpose).ShouldContain(KcLlmOptions.MissingSecretPurposeMessage);

    [TestCase(0)]
    [TestCase(-1)]
    public void A_response_cap_that_is_not_positive_stops_the_start(int maxBytes) =>
        StartFails(options => options.MaxResponseBytes = maxBytes).ShouldContain(KcLlmOptions.InvalidMaxResponseBytesMessage);

    [Test]
    public void The_defaults_are_distills_behaviour()
    {
        var options = new KcLlmOptions();

        options.Enabled.ShouldBeFalse();
        options.SecretPurpose.ShouldBeEmpty();
        options.Tasks.ShouldBeEmpty();
        options.ProviderSettingsLocked.ShouldBeFalse();
        options.DeepSeekDisableThinking.ShouldBeFalse();
        options.AllowKeyOverPlainHttp.ShouldBeFalse();
        options.MaxResponseBytes.ShouldBe(2 * 1024 * 1024);
    }

    [Test]
    public void Switching_the_llm_area_on_outside_the_AddCogiArtCommon_callback_stops_the_start()
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddCogiArtCommon<TestDbContext>(_ => { })
            .Configure<CogiArtCommonOptions>(options =>
            {
                options.Llm.Enabled = true;
                options.Llm.SecretPurpose = Purpose;
            })
            .BuildServiceProvider();

        Should.Throw<OptionsValidationException>(() => services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value)
            .Message.ShouldContain(KcLlmOptions.EnabledOutsideCallbackMessage);
    }

    private static string StartFails(Action<KcLlmOptions> configure) =>
        Should.Throw<OptionsValidationException>(() => Value(configure)).Message;

    private static CogiArtCommonOptions Value(Action<KcLlmOptions> configure)
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddCogiArtCommon<TestDbContext>(options =>
            {
                options.Llm.Enabled = true;
                options.Llm.SecretPurpose = Purpose;
                configure(options.Llm);
            })
            .BuildServiceProvider();
        return services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
    }
}