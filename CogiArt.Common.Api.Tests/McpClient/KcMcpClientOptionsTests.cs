// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// The McpClient switch and its settings: off by default with the plan's numbers, on only with the Auth area and a secret purpose of
/// its own (not the LLM or Auth one), an https host list of plain hosts, numbers in their ranges and a notice that is not blank. Every
/// refusal stops the start with its own message; switching the area on outside the callback stops it too.
/// </summary>
[TestFixture]
public class KcMcpClientOptionsTests
{
    internal const string ValidPurpose = "Test.McpClient.Tokens.v1";

    [Test]
    public void The_area_is_off_by_default_with_the_plans_numbers()
    {
        var options = new KcMcpClientOptions();

        options.Enabled.ShouldBeFalse();
        options.AllowedHttpsHosts.ShouldBeEmpty();
        options.CallDeadlineSeconds.ShouldBe(30);
        options.CheckDeadlineSeconds.ShouldBe(15);
        options.MaxResponseBytes.ShouldBe(1024 * 1024);
        options.MaxResultChars.ShouldBe(32_000);
        options.MaxArgumentBytes.ShouldBe(64 * 1024);
        options.MaxToolCallsPerRun.ShouldBe(10);
        options.MaxConcurrentCalls.ShouldBe(2);
        options.MaxConnections.ShouldBe(10);
        options.MaxToolsPerConnection.ShouldBe(64);
        options.MaxToolDescriptionChars.ShouldBe(2_000);
        options.MaxToolSchemaBytes.ShouldBe(32 * 1024);
        options.PendingConfirmationMinutes.ShouldBe(10);
        options.RunLifetimeMinutes.ShouldBe(30);
        options.AuditRetentionDays.ShouldBe(180);
        options.UntrustedContentNotice.ShouldBe(KcMcpClientOptions.DefaultUntrustedContentNotice);
    }

    [Test]
    public void A_valid_configuration_starts() => Value(_ => { }).McpClient.SecretPurpose.ShouldBe(ValidPurpose);

    [Test]
    public void Off_with_nothing_named_starts() => Value(_ => { }, enabled: false).McpClient.Enabled.ShouldBeFalse();

    [Test]
    public void The_area_without_auth_stops_the_start() =>
        StartFails(_ => { }, auth: false).ShouldContain(KcMcpClientOptions.WithoutAuthMessage);

    [Test]
    public void A_blank_purpose_stops_the_start() =>
        StartFails(options => options.SecretPurpose = " ").ShouldContain(KcMcpClientOptions.MissingSecretPurposeMessage);

    [Test]
    public void The_auth_purpose_cannot_be_the_token_purpose() =>
        StartFails(options => options.SecretPurpose = KcAuthOptionsTests.TestPurpose).ShouldContain(KcMcpClientOptions.SamePurposeMessage);

    [TestCase("*.lan")]
    [TestCase("https://host.lan")]
    [TestCase("host.lan:443")]
    [TestCase(" host.lan")]
    [TestCase("")]
    public void A_bad_https_host_stops_the_start(string host) =>
        StartFails(options => options.AllowedHttpsHosts = [host]).ShouldContain(KcMcpClientOptions.InvalidHostMessage);

    [Test]
    public void A_duplicate_https_host_stops_the_start() =>
        StartFails(options => options.AllowedHttpsHosts = ["apps.lan", "APPS.lan"]).ShouldContain(KcMcpClientOptions.InvalidHostMessage);

    [Test]
    public void Plain_hosts_and_addresses_start() =>
        Value(options => options.AllowedHttpsHosts = ["apps.lan", "192.168.1.5", "fd00::5"]).McpClient.AllowedHttpsHosts.Count.ShouldBe(3);

    [Test]
    public void A_number_outside_its_range_stops_the_start()
    {
        StartFails(options => options.CallDeadlineSeconds = 0).ShouldContain(KcMcpClientOptions.InvalidNumberMessage);
        StartFails(options => options.CallDeadlineSeconds = 301).ShouldContain(KcMcpClientOptions.InvalidNumberMessage);
        StartFails(options => options.MaxResponseBytes = 1000).ShouldContain(KcMcpClientOptions.InvalidNumberMessage);
        StartFails(options => options.MaxToolCallsPerRun = 0).ShouldContain(KcMcpClientOptions.InvalidNumberMessage);
        StartFails(options => options.MaxJobPollsPerRun = 121).ShouldContain(KcMcpClientOptions.InvalidNumberMessage);
        StartFails(options => options.MaxConcurrentCalls = 17).ShouldContain(KcMcpClientOptions.InvalidNumberMessage);
        StartFails(options => options.RunLifetimeMinutes = 4).ShouldContain(KcMcpClientOptions.InvalidNumberMessage);
        StartFails(options => options.AuditRetentionDays = 0).ShouldContain(KcMcpClientOptions.InvalidNumberMessage);
    }

    [Test]
    public void A_blank_or_long_notice_stops_the_start()
    {
        StartFails(options => options.UntrustedContentNotice = " ").ShouldContain(KcMcpClientOptions.InvalidUntrustedContentNoticeMessage);
        StartFails(options => options.UntrustedContentNotice = new string('n', 501)).ShouldContain(KcMcpClientOptions.InvalidUntrustedContentNoticeMessage);
    }

    [Test]
    public void The_area_flag_is_32() => ((int)CogiArtCommonAreas.McpClient).ShouldBe(32);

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
                options.McpClient.Enabled = true;
                Valid(options.McpClient);
            })
            .BuildServiceProvider();

        Should.Throw<OptionsValidationException>(() => services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value)
            .Message.ShouldContain(KcMcpClientOptions.EnabledOutsideCallbackMessage);
    }

    internal static void Valid(KcMcpClientOptions options) => options.SecretPurpose = ValidPurpose;

    private static string StartFails(Action<KcMcpClientOptions> configure, bool auth = true) =>
        Should.Throw<OptionsValidationException>(() => Value(configure, auth: auth)).Message;

    private static CogiArtCommonOptions Value(Action<KcMcpClientOptions> configure, bool enabled = true, bool auth = true)
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddCogiArtCommon<TestDbContext>(options =>
            {
                options.Auth.Enabled = auth;
                KcAuthOptionsTests.Valid(options.Auth);
                options.McpClient.Enabled = enabled;
                if (enabled)
                {
                    Valid(options.McpClient);
                }

                configure(options.McpClient);
            })
            .BuildServiceProvider();
        return services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
    }
}
