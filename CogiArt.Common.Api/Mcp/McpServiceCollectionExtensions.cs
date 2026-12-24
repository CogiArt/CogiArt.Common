// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp.Auth;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.Mcp.Jobs;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Protocol;

namespace CogiArt.Common.Api.Mcp;

/// <summary>
/// Registers the MCP area when the app switched it on. The visibility hook gets the default (own tokens) only when the app registered
/// none. The token scheme <see cref="KcMcpAuthentication.SchemeName"/> is added without touching the app's default scheme, with the
/// policy <see cref="KcMcpAuthentication.PolicyName"/> that accepts only it. Two log filters: the SDK's category
/// <see cref="SdkLogCategory"/> is switched off (it would log the method and tool names a caller sent) and the token handler's category
/// is lowered to Warning (the framework logs every challenge and failed sign-in at Information, a probing client would fill the log).
/// A rule for one provider beats every rule without a provider, so the host's default rule for the Windows event log
/// (<c>EventLog</c>, Warning) would let the SDK's warnings through: both filters are added for that provider too (by its alias). An app
/// that sets these categories itself in its logging configuration overrides them, and so does any other provider-specific rule of the app
/// (check with <c>McpGuards.LogFilterViolations</c>). Only the authorization core is registered (a
/// headless host starts without routing); a web app calls <c>AddAuthorization</c> itself, as for any authorized route. The server
/// reports the app's version (<see cref="KcMcpOptions.ServerVersion"/>, else <see cref="IMcpServerVersionSource"/>, by default the entry
/// assembly), never the library's; the start fails when neither gives one.
/// </summary>
internal static class McpServiceCollectionExtensions
{
    internal const string SdkLogCategory = "ModelContextProtocol";
    internal const string EventLogProviderAlias = "EventLog";
    internal const string NoRequestServicesMessage = "The MCP request has no service scope.";

    internal static IServiceCollection AddCogiArtCommonMcp<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.TryAddScoped<IMcpTokenVisibility, OwnMcpTokenVisibility>();
        services.TryAddScoped<IMcpOwnerGate, AlwaysActiveMcpOwnerGate>();
        services.TryAddSingleton<IMcpServerVersionSource, EntryAssemblyMcpServerVersionSource>();
        services.AddOptions<CogiArtCommonOptions>().Validate<IMcpServerVersionSource>(
            (value, source) => value.Mcp.ServerVersion is not null || source.Version is not null, KcMcpOptions.MissingServerVersionMessage);
        services.AddScoped<IMcpTokenRepository, McpTokenRepository<TContext>>();
        services.AddScoped<McpTokenService>();
        services.AddScoped<McpAppTokenService>();
        services.AddSingleton<McpFailureBrake>();
        services.AddSingleton<McpCallLimiter>();
        services.AddSingleton<McpJobRegistry>();
        services.AddHostedService<McpJobStopService>();
        services.AddSingleton<McpTokenCleanupService>();
        services.AddHostedService(provider => provider.GetRequiredService<McpTokenCleanupService>());
        services.AddScoped<McpToolDispatcher>();
        services.AddHostedService<McpToolCheckService>();
        services.AddMcpServer()
            .WithHttpTransport(transport =>
            {
                transport.SessionMode = HttpServerSessionMode.Stateless;
                transport.ConfigureSessionOptions = McpTokenScopeCapability.ApplyAsync;
            })
            .WithListToolsHandler((request, cancellationToken) => Dispatcher(request.Services).ListToolsAsync(request, cancellationToken))
            .WithCallToolHandler((request, cancellationToken) => Dispatcher(request.Services).CallToolAsync(request, cancellationToken));
        services.AddOptions<ModelContextProtocol.Server.McpServerOptions>()
            .Configure<IOptions<CogiArtCommonOptions>, IMcpServerVersionSource>((server, common, version) =>
            {
                server.ServerInfo = new Implementation
                {
                    Name = common.Value.Mcp.ServerName,
                    Version = common.Value.Mcp.ServerVersion ?? version.Version ?? string.Empty,
                };
                server.ServerInstructions = common.Value.Mcp.ServerInstructions;
            });
        services.AddLogging(logging => logging
            .AddFilter(SdkLogCategory, LogLevel.None)
            .AddFilter(typeof(McpTokenAuthenticationHandler).FullName, LogLevel.Warning));
        services.Configure<LoggerFilterOptions>(filters =>
        {
            filters.Rules.Add(new LoggerFilterRule(EventLogProviderAlias, SdkLogCategory, LogLevel.None, filter: null));
            filters.Rules.Add(new LoggerFilterRule(
                EventLogProviderAlias, typeof(McpTokenAuthenticationHandler).FullName, LogLevel.Warning, filter: null));
        });
        services.AddAuthentication()
            .AddScheme<McpTokenSchemeOptions, McpTokenAuthenticationHandler>(KcMcpAuthentication.SchemeName, configureOptions: null);
        services.AddAuthorizationCore(authorization => authorization.AddPolicy(
            KcMcpAuthentication.PolicyName,
            new AuthorizationPolicyBuilder(KcMcpAuthentication.SchemeName).RequireAuthenticatedUser().Build()));
        return services;
    }

    private static McpToolDispatcher Dispatcher(IServiceProvider? services) =>
        (services ?? throw new InvalidOperationException(NoRequestServicesMessage)).GetRequiredService<McpToolDispatcher>();
}
