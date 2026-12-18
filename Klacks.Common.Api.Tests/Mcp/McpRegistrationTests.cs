// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using Klacks.Common.Api.Core;
using Klacks.Common.Api.Mcp.Tokens;
using Klacks.Common.Api.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Common.Api.Tests.Mcp;

/// <summary>
/// The MCP services are registered only with the area on; the visibility hook defaults to the caller's own tokens and an app's own
/// registration (before or after <c>AddKlacksCommon</c>) wins.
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

    private static ServiceProvider Build(bool enabled, Action<IServiceCollection>? before = null)
    {
        var collection = new ServiceCollection().AddLogging();
        collection.AddDbContext<McpTestDbContext>(options => options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        before?.Invoke(collection);
        collection.AddKlacksCommon<McpTestDbContext>(options =>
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
}
