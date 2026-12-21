// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// The MCP services are registered only with the area on; the visibility hook defaults to the caller's own tokens and an app's own
/// registration (before or after <c>AddCogiArtCommon</c>) wins.
/// </summary>
[TestFixture]
public class McpRegistrationTests
{
    [Test]
    public void Off_registers_no_mcp_service()
    {
        using var services = Build(enabled: false);

        services.CreateScope().ServiceProvider.GetService<McpTokenService>().ShouldBeNull();
    }

    [Test]
    public void On_registers_the_token_service_with_the_own_tokens_visibility()
    {
        using var services = Build(enabled: true);
        using var scope = services.CreateScope();

        scope.ServiceProvider.GetService<McpTokenService>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<IMcpTokenVisibility>().ShouldBeOfType<OwnMcpTokenVisibility>();
    }

    [Test]
    public void An_app_visibility_registered_before_wins()
    {
        using var services = Build(enabled: true, before: collection => collection.AddScoped<IMcpTokenVisibility, AppVisibility>());
        using var scope = services.CreateScope();

        scope.ServiceProvider.GetRequiredService<IMcpTokenVisibility>().ShouldBeOfType<AppVisibility>();
    }

    [Test]
    public void The_sdk_stays_silent_and_the_handler_at_warning_also_for_the_event_log_provider_and_its_default_rule()
    {
        using var services = Build(enabled: true, before: collection => collection.AddLogging(logging => logging
            .AddProvider(new EventLogStandIn())
            .AddFilter<EventLogStandIn>(null, LogLevel.Warning)));
        var factory = services.GetRequiredService<ILoggerFactory>();

        factory.CreateLogger("ModelContextProtocol.Server.McpServer").IsEnabled(LogLevel.Critical).ShouldBeFalse();
        factory.CreateLogger(typeof(CogiArt.Common.Api.Mcp.Auth.McpTokenAuthenticationHandler).FullName!).IsEnabled(LogLevel.Information).ShouldBeFalse();
        CogiArt.Common.Api.Mcp.Guards.McpGuards.LogFilterViolations(services).ShouldBeEmpty();
    }

    [Test]
    public void The_stand_in_carries_the_alias_of_the_real_event_log_provider() =>
        System.Reflection.CustomAttributeExtensions.GetCustomAttribute<ProviderAliasAttribute>(
                typeof(Microsoft.Extensions.Logging.EventLog.EventLogLoggerProvider))!.Alias
            .ShouldBe(System.Reflection.CustomAttributeExtensions.GetCustomAttribute<ProviderAliasAttribute>(typeof(EventLogStandIn))!.Alias);

    private static ServiceProvider Build(bool enabled, Action<IServiceCollection>? before = null)
    {
        var collection = new ServiceCollection().AddLogging();
        collection.AddDbContext<McpTestDbContext>(options => options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        before?.Invoke(collection);
        collection.AddCogiArtCommon<McpTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Mcp.Enabled = enabled;
            KcMcpOptionsTests.Valid(options.Mcp);
        });
        return collection.BuildServiceProvider();
    }

    private sealed class AppVisibility : IMcpTokenVisibility
    {
        public Expression<Func<McpAccessToken, bool>> Visible() => _ => true;
    }

    [ProviderAlias("EventLog")]
    private sealed class EventLogStandIn : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new AlwaysOnLogger();

        public void Dispose()
        {
        }
    }

    private sealed class AlwaysOnLogger : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
        }
    }
}
