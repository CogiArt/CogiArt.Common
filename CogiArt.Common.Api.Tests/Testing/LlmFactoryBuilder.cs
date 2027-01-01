// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Masking;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Tasks;
using CogiArt.Common.Api.Llm.Usage;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// Builds the LLM provider factory and its collaborators on the test database, with the test tasks declared.
/// </summary>
internal static class LlmFactoryBuilder
{
    internal const string WritingTask = "writing";
    internal const string SecretPurpose = "CogiArt.Common.Tests.Llm.v1";

    internal static CogiArtCommonOptions Options() => new()
    {
        Llm = new KcLlmOptions
        {
            SecretPurpose = SecretPurpose,
            Tasks = [new KcLlmTask(WritingTask, "llm.task.writing"), new KcLlmTask(LlmTaskKeys.SpeechCorrection, "llm.task.speech-correction")],
        },
    };

    internal static DataProtectionSecretProtector Protector() =>
        new(new EphemeralDataProtectionProvider(), Microsoft.Extensions.Options.Options.Create(Options()));

    internal static IServiceCollection AddLlmTestServices(this IServiceCollection services) =>
        services.AddLogging().AddSingleton(Microsoft.Extensions.Options.Options.Create(Options()));

    internal static LlmModelUsability Usability(
        ISecretProtector protector, ILogger<LlmModelUsability>? logger = null, UnreadableKeyLog? reported = null) =>
        new(new LlmEndpointPolicy(Microsoft.Extensions.Options.Options.Create(Options())), protector, reported ?? new UnreadableKeyLog(),
            logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<LlmModelUsability>.Instance);

    internal static LlmProviderFactory Factory(
        IServiceProvider services, TestDbContext context, ISecretProtector protector, ILogger<LlmProviderFactory> logger,
        ILlmSettingsRepository? settings = null, ILlmCallRecorder? recorder = null,
        ILlmMaskValueSource? maskValues = null)
    {
        var options = Microsoft.Extensions.Options.Options.Create(Options());
        return new LlmProviderFactory(
            services,
            services.GetRequiredService<IHttpClientFactory>(),
            settings ?? new LlmSettingsRepository<TestDbContext>(context),
            new LlmTaskModelRepository<TestDbContext>(context),
            new LlmTaskRegistry(options),
            Usability(protector, new ForwardingLogger<LlmModelUsability>(logger)),
            logger,
            new NoLlmProviderRest(),
            recorder,
            maskValues: maskValues);
    }
}