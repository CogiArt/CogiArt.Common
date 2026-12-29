// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace CogiArt.Common.Api.Retention;

/// <summary>Registers <see cref="IConversationRetention"/>; <c>AddCogiArtCommon</c> calls it, so calling it again changes nothing.</summary>
public static class ConversationRetentionServiceCollectionExtensions
{
    public static IServiceCollection AddCogiArtCommonConversationRetention(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddLogging();
        services.TryAddSingleton<ConversationRetention>();
        services.TryAddSingleton<IConversationRetention>(provider => provider.GetRequiredService<ConversationRetention>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, ConversationRetentionLoadService>());
        return services;
    }
}
