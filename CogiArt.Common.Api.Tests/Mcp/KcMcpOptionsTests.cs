// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// The MCP area is off by default and is checked at start only when on: the app names a token prefix and a server name, the route is a
/// plain path, every number is positive, allowed origins are bare origins and scopes are distinct words with a default among them. The
/// switch is only honoured inside the <c>AddCogiArtCommon</c> callback.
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
    public void One_owner_cannot_fill_the_global_call_window_or_every_job_slot_by_default()
    {
        var options = new KcMcpOptions();
        var limits = options.Limits;

        limits.CallsGlobal.ShouldBeGreaterThan(options.MaxActiveTokensPerOwner * limits.CallsPerToken);
        limits.CallsPerOwner.ShouldBeLessThan(limits.CallsGlobal);
        limits.CallsPerToken.ShouldBeLessThanOrEqualTo(limits.CallsPerOwner);
        limits.JobsPerProcess.ShouldBe(4);
        limits.JobsPerOwner.ShouldBe(1);
        limits.JobsPerToken.ShouldBeLessThanOrEqualTo(limits.JobsPerOwner);
        Value(_ => { }).Mcp.Limits.CallsPerOwner.ShouldBe(120);
    }

    [TestCase(61, 60, 1200, 1, 1, 4)]
    [TestCase(60, 1200, 1200, 1, 1, 4)]
    [TestCase(60, 120, 1200, 2, 1, 4)]
    [TestCase(60, 120, 1200, 1, 4, 4)]
    public void Limits_that_do_not_nest_stop_the_start(int perToken, int perOwner, int global, int jobsPerToken, int jobsPerOwner, int jobsPerProcess) =>
        StartFails(options =>
        {
            options.Limits.CallsPerToken = perToken;
            options.Limits.CallsPerOwner = perOwner;
            options.Limits.CallsGlobal = global;
            options.Limits.JobsPerToken = jobsPerToken;
            options.Limits.JobsPerOwner = jobsPerOwner;
            options.Limits.JobsPerProcess = jobsPerProcess;
        }).ShouldContain(KcMcpOptions.InconsistentLimitsMessage);

    [Test]
    public void Confirm_scopes_and_the_result_limit_default_to_none_and_the_cap() =>
        Value(_ => { }).Mcp.ShouldSatisfyAllConditions(
            options => options.ConfirmScopes.ShouldBeEmpty(),
            options => options.Limits.MaxResultChars.ShouldBe(CogiArt.Common.Api.Mcp.Tools.McpResultCap.MaxResultChars));

    [Test]
    public void A_declared_confirm_scope_other_than_the_default_starts() =>
        Value(options =>
        {
            options.Scopes = ["masked", "real"];
            options.DefaultScope = "masked";
            options.ConfirmScopes = ["real"];
        }).Mcp.ConfirmScopes.ShouldBe(["real"]);

    [TestCase("other")]
    [TestCase("masked")]
    public void A_confirm_scope_that_is_undeclared_or_the_default_stops_the_start(string confirmScope) =>
        StartFails(options =>
        {
            options.Scopes = ["masked", "real"];
            options.DefaultScope = "masked";
            options.ConfirmScopes = [confirmScope];
        }).ShouldContain(KcMcpOptions.InvalidScopeMessage);

    [Test]
    public void A_duplicate_confirm_scope_stops_the_start() =>
        StartFails(options =>
        {
            options.Scopes = ["masked", "real"];
            options.ConfirmScopes = ["real", "real"];
        }).ShouldContain(KcMcpOptions.InvalidScopeMessage);

    [Test]
    public void App_partners_with_a_declared_scope_start() =>
        Value(options =>
        {
            options.Scopes = ["masked", "real"];
            options.AppPartners = [new KcMcpAppPartner("partner", "Partner app", "masked"), new KcMcpAppPartner("other", "Other app", "masked", 3)];
        }).Mcp.AppPartners.Count.ShouldBe(2);

    [TestCase("Partner", "Partner app", "masked")]
    [TestCase("", "Partner app", "masked")]
    [TestCase("partner", "", "masked")]
    [TestCase("partner", " Partner", "masked")]
    [TestCase("partner", "zero\u200Bwidth", "masked")]
    [TestCase("partner", "Partner app", "real")]
    [TestCase("partner", "Partner app", "undeclared")]
    [TestCase("partner", "Partner app", null)]
    [TestCase("twice", "Partner app", "masked")]
    public void An_app_partner_that_breaks_a_rule_stops_the_start(string app, string label, string? scope) =>
        StartFails(options =>
        {
            options.Scopes = ["masked", "real"];
            options.ConfirmScopes = ["real"];
            options.AppPartners = [new KcMcpAppPartner("twice", "Partner app", "masked"), new KcMcpAppPartner(app, label, scope)];
        }).ShouldContain(KcMcpOptions.InvalidAppPartnerMessage);

    [TestCase(0)]
    [TestCase(KcMcpLimits.MinResultChars - 1)]
    [TestCase(CogiArt.Common.Api.Mcp.Tools.McpResultCap.MaxResultChars + 1)]
    public void A_result_limit_outside_the_floor_and_the_cap_stops_the_start(int maxResultChars) =>
        StartFails(options => options.Limits.MaxResultChars = maxResultChars).ShouldContain(KcMcpOptions.InvalidNumberMessage);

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

    [TestCase(-1)]
    [TestCase(0)]
    [TestCase(366)]
    [TestCase(int.MaxValue)]
    public void A_token_lifetime_outside_1_to_365_days_stops_the_start(int days) =>
        StartFails(options => options.TokenLifetimeDays = days).ShouldContain(KcMcpOptions.InvalidNumberMessage);

    [TestCase(1)]
    [TestCase(365)]
    public void A_token_lifetime_of_1_to_365_days_starts(int days) =>
        Value(options => options.TokenLifetimeDays = days).Mcp.TokenLifetimeDays.ShouldBe(days);

    [Test]
    public void The_job_wait_defaults_to_25_seconds_in_milliseconds() => new KcMcpLimits().JobWaitMilliseconds.ShouldBe(25_000);

    [Test]
    public void The_removed_job_wait_seconds_from_a_bound_configuration_stops_the_start_naming_the_new_key() =>
        StartFails(options => Section("JobWaitSeconds", "25").Bind(options)).ShouldContain(KcMcpLimits.JobWaitSecondsRemovedMessage);

    [Test]
    public void The_job_wait_in_milliseconds_binds_from_a_configuration() =>
        Value(options => Section("JobWaitMilliseconds", "1500").Bind(options)).Mcp.Limits.JobWaitMilliseconds.ShouldBe(1500);

    private static IConfigurationSection Section(string limit, string value) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [$"Mcp:Limits:{limit}"] = value })
            .Build()
            .GetSection("Mcp");

    [Test]
    public void A_zero_job_wait_stops_the_start() =>
        StartFails(options => options.Limits.JobWaitMilliseconds = 0).ShouldContain(KcMcpOptions.InvalidNumberMessage);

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
    public void The_untrusted_content_notice_defaults_to_the_library_text() =>
        new KcMcpOptions().UntrustedContentNotice.ShouldBe(CogiArt.Common.Api.Mcp.Tools.McpToolTexts.UntrustedContentNotice);

    [TestCase("")]
    [TestCase("   ")]
    public void A_blank_untrusted_content_notice_stops_the_start(string notice) =>
        StartFails(options => options.UntrustedContentNotice = notice).ShouldContain(KcMcpOptions.InvalidUntrustedContentNoticeMessage);

    [Test]
    public void An_untrusted_content_notice_over_1000_characters_stops_the_start() =>
        StartFails(options => options.UntrustedContentNotice = new string('a', 1001)).ShouldContain(KcMcpOptions.InvalidUntrustedContentNoticeMessage);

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
    public void The_default_owner_id_without_a_single_owner_confirmation_stops_the_start() =>
        StartFails(options => options.SingleOwner = false).ShouldContain(KcMcpOptions.SingleOwnerNotConfirmedMessage);

    [Test]
    public void The_default_owner_id_with_the_single_owner_confirmation_starts() =>
        Value(options => options.SingleOwner = true).Mcp.SingleOwner.ShouldBeTrue();

    [Test]
    public void An_app_owner_id_starts_without_the_single_owner_confirmation()
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddScoped<ICurrentOwnerId, AppOwnerId>()
            .AddCogiArtCommon<TestDbContext>(options =>
            {
                options.Mcp.Enabled = true;
                Valid(options.Mcp);
            })
            .BuildServiceProvider();

        services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Mcp.SingleOwner.ShouldBeFalse();
    }

    [Test]
    public void Switching_the_mcp_area_on_outside_the_AddCogiArtCommon_callback_stops_the_start()
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddCogiArtCommon<TestDbContext>(_ => { })
            .Configure<CogiArtCommonOptions>(options =>
            {
                options.Mcp.Enabled = true;
                Valid(options.Mcp);
            })
            .BuildServiceProvider();

        Should.Throw<OptionsValidationException>(() => services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value)
            .Message.ShouldContain(KcMcpOptions.EnabledOutsideCallbackMessage);
    }

    internal const string ValidPrefix = "test_mcp_";
    internal const string ValidServerName = "test-server";

    internal static void Valid(KcMcpOptions options)
    {
        options.TokenPrefix = ValidPrefix;
        options.ServerName = ValidServerName;
    }

    private sealed class AppOwnerId : ICurrentOwnerId
    {
        public int Value => 3;
    }

    private static string StartFails(Action<KcMcpOptions> configure) =>
        Should.Throw<OptionsValidationException>(() => Value(configure)).Message;

    private static CogiArtCommonOptions Value(Action<KcMcpOptions> configure, bool enabled = true)
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddCogiArtCommon<TestDbContext>(options =>
            {
                options.Mcp.Enabled = enabled;
                if (enabled)
                {
                    Valid(options.Mcp);
                    options.Mcp.SingleOwner = true;
                }

                configure(options.Mcp);
            })
            .BuildServiceProvider();
        return services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
    }
}
