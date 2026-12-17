// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Llm;
using Klacks.Common.Api.Llm.Secrets;
using Klacks.Common.Api.LlmSpeech;
using Klacks.Common.Api.Preferences;
using Klacks.Common.Api.Speech;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Klacks.Common.Api.Core;

/// <summary>
/// Registers the library's services over the app's own database context. The ports (<see cref="ICurrentOwnerId"/>,
/// <see cref="IUiLanguageChangedHook"/>, <see cref="TimeProvider"/> and those of the LLM and the speech area) get defaults only when the
/// app registered none, so an app may register its own before this call. Without its own correction model or cloud source the speech
/// area uses the LLM area's (the task <c>speech-correction</c> or the default model, unmasked; the stored provider keys). The speech
/// address, the LLM tasks and the secret purpose are checked when the app starts. The library never configures Data Protection: the app calls <c>AddDataProtection</c> (application name,
/// key ring) and the default <see cref="ISecretProtector"/> only consumes its <c>IDataProtectionProvider</c>.
/// </summary>
public static class KlacksCommonServiceCollectionExtensions
{
    public static IServiceCollection AddKlacksCommon<TContext>(this IServiceCollection services, Action<KlacksCommonOptions>? configure = null)
        where TContext : DbContext
    {
        var options = services.AddOptions<KlacksCommonOptions>();
        if (configure is not null)
        {
            options.Configure(configure);
        }

        options.Validate(value => value.Speech.NormalizedLocalSttUrl is not null, KcSpeechOptions.InvalidAddressMessage)
            .Validate(value => KcLlmOptions.AreTasksValid(value.Llm.Tasks), KcLlmOptions.InvalidTaskMessage)
            .Validate(value => !string.IsNullOrWhiteSpace(value.Llm.SecretPurpose), KcLlmOptions.MissingSecretPurposeMessage)
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<ICurrentOwnerId, SingleOwnerId>();
        services.TryAddScoped<IUiLanguageChangedHook, NoUiLanguageChangedHook>();
        services.AddScoped<IOwnerPreferenceRepository, OwnerPreferenceRepository<TContext>>();
        services.AddScoped<OwnerPreferenceService>();
        services.AddKlacksCommonLlm<TContext>();
        services.AddKlacksCommonLlmSpeech();
        services.AddKlacksCommonSpeech<TContext>();
        return services;
    }
}
