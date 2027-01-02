// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>Switches the masking of personal values on for every model the provider factory resolves that is not local.</summary>
public static class LlmMaskingServiceCollectionExtensions
{
    /// <typeparam name="TSource">Gives the app's own values; one instance serves the whole app</typeparam>
    /// <param name="services">The services of the app, with the LLM area on</param>
    public static IServiceCollection AddCogiArtCommonLlmMasking<TSource>(this IServiceCollection services)
        where TSource : class, ILlmMaskValueSource =>
        services.AddSingleton<ILlmMaskValueSource, TSource>();
}
