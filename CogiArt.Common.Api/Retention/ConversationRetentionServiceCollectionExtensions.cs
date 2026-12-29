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

    /// <summary>
    /// For an app that takes only the sign-in (<c>AppLink.SignInOnlyEnabled</c>): it follows the house over that link, keeps the last
    /// valid value in <typeparamref name="TStore"/> and asks at start and every <c>AppLink.CheckInterval</c>. It asks for this one
    /// section and nothing else. Without this call such an app keeps the default.
    /// </summary>
    public static IServiceCollection AddCogiArtCommonKeptConversationRetention<TStore>(this IServiceCollection services)
        where TStore : class, IKeptConversationRetention
    {
        services.AddCogiArtCommonConversationRetention();
        services.AddScoped<IKeptConversationRetention, TStore>();
        services.TryAddScoped<IConversationRetentionOrigin, LinkedConversationRetentionOrigin>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, ConversationRetentionRefreshService>());
        return services;
    }
}
