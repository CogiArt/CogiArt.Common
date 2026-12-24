// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Devices;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Devices;

/// <summary>
/// The Devices switch and its settings: off by default with the plan's numbers, on only with the Auth area, a token prefix of its own
/// (never the MCP one), at least one scope, a link scheme that is no web or file scheme, and an origin list of origins or the two
/// extension wildcards. Every refusal stops the start with its own message.
/// </summary>
[TestFixture]
public class KcDevicesOptionsTests
{
    internal const string ValidPrefix = "test_dev_";
    internal const string ValidScope = "fetch";

    [Test]
    public void The_area_is_off_by_default_with_the_plans_numbers()
    {
        var options = new KcDevicesOptions();

        options.Enabled.ShouldBeFalse();
        options.PairingCodeLifetimeMinutes.ShouldBe(10);
        options.MaxPairingFailures.ShouldBe(50);
        options.GlobalPairingFailureIntervalMilliseconds.ShouldBe(1000);
        options.MaxActiveDevices.ShouldBe(10);
        options.IdleExpiryDays.ShouldBe(90);
        options.MaxLifetimeDays.ShouldBe(365);
        options.LastUsedWriteIntervalSeconds.ShouldBe(300);
        options.RetentionDays.ShouldBe(30);
        options.EventRetentionDays.ShouldBe(180);
        options.OriginMode.ShouldBe(DeviceOriginMode.RefuseAny);
        options.LinkScheme.ShouldBeNull();
        options.Brake.FailedSignInsPerAddress.ShouldBe(20);
    }

    [Test]
    public void A_valid_configuration_starts() => Value(_ => { }).Devices.TokenPrefix.ShouldBe(ValidPrefix);

    [Test]
    public void Off_with_nothing_named_starts() => Value(_ => { }, enabled: false).Devices.Enabled.ShouldBeFalse();

    [Test]
    public void Devices_without_the_auth_area_stops_the_start() =>
        StartFails(_ => { }, auth: false).ShouldContain(KcDevicesOptions.WithoutAuthMessage);

    [TestCase("")]
    [TestCase("Dev_")]
    [TestCase("dev")]
    public void A_bad_token_prefix_stops_the_start(string prefix) =>
        StartFails(options => options.TokenPrefix = prefix).ShouldContain(KcDevicesOptions.InvalidTokenPrefixMessage);

    [Test]
    public void The_mcp_token_prefix_cannot_be_the_device_prefix() =>
        StartFails(options => options.TokenPrefix = KcMcpOptionsTests.ValidPrefix, mcp: true).ShouldContain(KcDevicesOptions.SamePrefixAsMcpMessage);

    [Test]
    public void Without_a_scope_the_start_stops() =>
        StartFails(options => options.Scopes = []).ShouldContain(KcDevicesOptions.InvalidScopeMessage);

    [Test]
    public void A_default_scope_outside_the_scopes_stops_the_start() =>
        StartFails(options => options.DefaultScope = "other").ShouldContain(KcDevicesOptions.InvalidScopeMessage);

    [TestCase("https")]
    [TestCase("http")]
    [TestCase("file")]
    [TestCase("javascript")]
    [TestCase("Myapp")]
    [TestCase("x")]
    public void A_web_file_or_malformed_link_scheme_stops_the_start(string scheme) =>
        StartFails(options => options.LinkScheme = scheme).ShouldContain(KcDevicesOptions.InvalidLinkSchemeMessage);

    [Test]
    public void An_app_link_scheme_starts() => Value(options => options.LinkScheme = "my-app").Devices.LinkScheme.ShouldBe("my-app");

    [TestCase("https://example.org/path")]
    [TestCase("*")]
    [TestCase("https://*.example.org")]
    public void A_bad_allowed_origin_stops_the_start(string origin) =>
        StartFails(options => options.AllowedOrigins = [origin]).ShouldContain(KcDevicesOptions.InvalidOriginMessage);

    [Test]
    public void Extension_wildcards_and_exact_origins_start() =>
        Value(options => options.AllowedOrigins = ["chrome-extension://*", "https://example.org"]).Devices.AllowedOrigins.Count.ShouldBe(2);

    [Test]
    public void A_zero_number_stops_the_start()
    {
        StartFails(options => options.PairingCodeLifetimeMinutes = 0).ShouldContain(KcDevicesOptions.InvalidNumberMessage);
        StartFails(options => options.MaxLifetimeDays = 0).ShouldContain(KcDevicesOptions.InvalidNumberMessage);
        StartFails(options => options.GlobalPairingFailureIntervalMilliseconds = 0).ShouldContain(KcDevicesOptions.InvalidNumberMessage);
        StartFails(options => options.MaxPairingFailures = 101).ShouldContain(KcDevicesOptions.InvalidNumberMessage);
        StartFails(options => options.Brake.FailedSignInsPerAddress = 0).ShouldContain(KcDevicesOptions.InvalidNumberMessage);
    }

    [TestCase(-1)]
    [TestCase(366)]
    [TestCase(int.MaxValue)]
    public void A_device_lifetime_outside_1_to_365_days_stops_the_start(int days) =>
        StartFails(options => options.MaxLifetimeDays = days).ShouldContain(KcDevicesOptions.InvalidNumberMessage);

    [TestCase(1)]
    [TestCase(365)]
    public void A_device_lifetime_of_1_to_365_days_starts(int days) =>
        Value(options => options.MaxLifetimeDays = days).Devices.MaxLifetimeDays.ShouldBe(days);

    [Test]
    public void A_device_lifetime_cannot_be_left_out() =>
        typeof(KcDevicesOptions).GetProperty(nameof(KcDevicesOptions.MaxLifetimeDays))!.PropertyType.ShouldBe(typeof(int));

    [Test]
    public void Switching_the_area_on_outside_the_callback_stops_the_start()
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddCogiArtCommon<TestDbContext>(options =>
            {
                options.Auth.Enabled = true;
                KcAuthOptionsTests.Valid(options.Auth);
            })
            .Configure<CogiArtCommonOptions>(options =>
            {
                options.Devices.Enabled = true;
                Valid(options.Devices);
            })
            .BuildServiceProvider();

        Should.Throw<OptionsValidationException>(() => services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value)
            .Message.ShouldContain(KcDevicesOptions.EnabledOutsideCallbackMessage);
    }

    internal static void Valid(KcDevicesOptions options)
    {
        options.TokenPrefix = ValidPrefix;
        options.Scopes = [ValidScope];
        options.DefaultScope = ValidScope;
    }

    private static string StartFails(Action<KcDevicesOptions> configure, bool auth = true, bool mcp = false) =>
        Should.Throw<OptionsValidationException>(() => Value(configure, auth: auth, mcp: mcp)).Message;

    private static CogiArtCommonOptions Value(Action<KcDevicesOptions> configure, bool enabled = true, bool auth = true, bool mcp = false)
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddCogiArtCommon<TestDbContext>(options =>
            {
                options.Auth.Enabled = auth;
                KcAuthOptionsTests.Valid(options.Auth);
                options.Mcp.Enabled = mcp;
                if (mcp)
                {
                    KcMcpOptionsTests.Valid(options.Mcp);
                }

                options.Devices.Enabled = enabled;
                if (enabled)
                {
                    Valid(options.Devices);
                }

                configure(options.Devices);
            })
            .BuildServiceProvider();
        return services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
    }
}
