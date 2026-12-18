// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Common.Api.Mcp;
using Klacks.Common.Api.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Common.Api.Tests.Mcp;

/// <summary>
/// The MCP area is off by default and is checked at start only when on: the app names a token prefix and a server name, the route is a
/// plain path, every number is positive, allowed origins are bare origins and scopes are distinct words with a default among them. The
/// switch is only honoured inside the <c>AddKlacksCommon</c> callback.
/// </summary>
[TestFixture]
public class KcMcpOptionsTests
{
    [Test]
    public void The_area_is_off_by_default_with_safe_defaults()
    {
        var options = new KcMcpOptions();

        options.Enabled.ShouldBeFalse();
        options.Route.ShouldBe("/mcp");
        options.TokenLifetimeDays.ShouldBe(90);
        options.MaxActiveTokensPerOwner.ShouldBe(10);
        options.OriginMode.ShouldBe(McpOriginMode.RefuseAny);
        options.AllowedOrigins.ShouldBeEmpty();
        options.Limits.FailedSignInsPerAddress.ShouldBe(20);
        options.Limits.CallsPerToken.ShouldBe(60);
    }

    [Test]
    public void Off_with_nothing_named_starts() => Value(_ => { }, enabled: false).Mcp.Enabled.ShouldBeFalse();

    [Test]
    public void A_valid_configuration_starts() => Value(_ => { }).Mcp.TokenPrefix.ShouldBe(ValidPrefix);

    [TestCase("")]
    [TestCase("app_mcp")]
    [TestCase("App_mcp_")]
    [TestCase("1app_")]
    [TestCase("a_")]
    [TestCase("app-mcp_")]
    public void A_malformed_token_prefix_stops_the_start(string prefix) =>
        StartFails(options => options.TokenPrefix = prefix).ShouldContain(KcMcpOptions.InvalidTokenPrefixMessage);

    [TestCase("")]
    [TestCase("My App")]
    [TestCase("-app")]
    public void A_malformed_server_name_stops_the_start(string name) =>
        StartFails(options => options.ServerName = name).ShouldContain(KcMcpOptions.InvalidServerNameMessage);

    [TestCase("")]
    [TestCase("mcp")]
    [TestCase("/mcp/")]
    [TestCase("/MCP")]
    [TestCase("/mcp?x=1")]
    public void A_malformed_route_stops_the_start(string route) =>
        StartFails(options => options.Route = route).ShouldContain(KcMcpOptions.InvalidRouteMessage);

    [Test]
    public void A_nested_route_starts() => Value(options => options.Route = "/api/mcp").Mcp.Route.ShouldBe("/api/mcp");

    [Test]
    public void A_zero_lifetime_stops_the_start() =>
        StartFails(options => options.TokenLifetimeDays = 0).ShouldContain(KcMcpOptions.InvalidNumberMessage);

    [Test]
    public void A_zero_limit_stops_the_start() =>
        StartFails(options => options.Limits.FailedSignInsPerAddress = 0).ShouldContain(KcMcpOptions.InvalidNumberMessage);

    [TestCase("https://example.org/")]
    [TestCase("https://example.org/path")]
    [TestCase("example.org")]
    [TestCase("ftp://example.org")]
    public void A_malformed_allowed_origin_stops_the_start(string origin) =>
        StartFails(options => options.AllowedOrigins = [origin]).ShouldContain(KcMcpOptions.InvalidOriginMessage);

    [Test]
    public void A_bare_origin_with_port_starts() =>
        Value(options => options.AllowedOrigins = ["https://example.org:8443"]).Mcp.AllowedOrigins.Count.ShouldBe(1);

    [Test]
    public void Duplicate_scopes_stop_the_start() =>
        StartFails(options => options.Scopes = ["work", "work"]).ShouldContain(KcMcpOptions.InvalidScopeMessage);

    [Test]
    public void A_default_scope_that_is_not_declared_stops_the_start() =>
        StartFails(options =>
        {
            options.Scopes = ["work"];
            options.DefaultScope = "private";
        }).ShouldContain(KcMcpOptions.InvalidScopeMessage);

    [Test]
    public void Declared_scopes_with_their_default_start() =>
        Value(options =>
        {
            options.Scopes = ["work", "all"];
            options.DefaultScope = "work";
        }).Mcp.DefaultScope.ShouldBe("work");

    [Test]
    public void Switching_the_mcp_area_on_outside_the_AddKlacksCommon_callback_stops_the_start()
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddKlacksCommon<TestDbContext>(_ => { })
            .Configure<KlacksCommonOptions>(options =>
            {
                options.Mcp.Enabled = true;
                Valid(options.Mcp);
            })
            .BuildServiceProvider();

        Should.Throw<OptionsValidationException>(() => services.GetRequiredService<IOptions<KlacksCommonOptions>>().Value)
            .Message.ShouldContain(KcMcpOptions.EnabledOutsideCallbackMessage);
    }

    internal const string ValidPrefix = "test_mcp_";
    internal const string ValidServerName = "test-server";

    internal static void Valid(KcMcpOptions options)
    {
        options.TokenPrefix = ValidPrefix;
        options.ServerName = ValidServerName;
    }

    private static string StartFails(Action<KcMcpOptions> configure) =>
        Should.Throw<OptionsValidationException>(() => Value(configure)).Message;

    private static KlacksCommonOptions Value(Action<KcMcpOptions> configure, bool enabled = true)
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddKlacksCommon<TestDbContext>(options =>
            {
                options.Mcp.Enabled = enabled;
                if (enabled)
                {
                    Valid(options.Mcp);
                }

                configure(options.Mcp);
            })
            .BuildServiceProvider();
        return services.GetRequiredService<IOptions<KlacksCommonOptions>>().Value;
    }
}
