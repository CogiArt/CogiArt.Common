// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// The MCP server reports the app's version, not the library's: by default the entry assembly's informational version (else its
/// assembly version, cut to 50 characters); an explicit <c>o.Mcp.ServerVersion</c> wins and is checked at start.
/// </summary>
[TestFixture]
public class McpServerVersionTests
{
    private const string AppVersion = "7.3.1+app";

    [Test]
    public void By_default_the_server_reports_the_version_source_not_the_library_version()
    {
        var version = ServerVersion(new FixedVersionSource(AppVersion), _ => { });

        version.ShouldBe(AppVersion);
        version.ShouldNotBe(LibraryInformationalVersion());
    }

    [Test]
    public void An_explicit_server_version_wins_over_the_source() =>
        ServerVersion(new FixedVersionSource(AppVersion), options => options.ServerVersion = "2.0.0").ShouldBe("2.0.0");

    [Test]
    public void The_default_source_reads_the_entry_assembly() =>
        new EntryAssemblyMcpServerVersionSource().Version.ShouldBe(EntryAssemblyMcpServerVersionSource.Read(Assembly.GetEntryAssembly()));

    [Test]
    public void The_default_source_reads_the_informational_version_of_an_assembly()
    {
        var assembly = typeof(McpServerVersionTests).Assembly;
        var expected = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

        EntryAssemblyMcpServerVersionSource.Read(assembly).ShouldBe(expected[..Math.Min(expected.Length, KcMcpOptions.MaxServerVersionLength)]);
    }

    [Test]
    public void The_default_source_never_reads_the_library_version_for_another_assembly() =>
        EntryAssemblyMcpServerVersionSource.Read(typeof(object).Assembly).ShouldNotBe(LibraryInformationalVersion());

    [Test]
    public void No_assembly_gives_no_version() => EntryAssemblyMcpServerVersionSource.Read(null).ShouldBeNull();

    [Test]
    public void An_over_long_informational_version_is_cut_to_the_limit() =>
        EntryAssemblyMcpServerVersionSource.Pick("1.0.0-preview.1+" + new string('a', 60), new Version(1, 0)).ShouldBe(
            ("1.0.0-preview.1+" + new string('a', 60))[..KcMcpOptions.MaxServerVersionLength]);

    [Test]
    public void An_informational_version_with_spaces_falls_back_to_the_assembly_version() =>
        EntryAssemblyMcpServerVersionSource.Pick("1.0 beta", new Version(1, 2, 3, 0)).ShouldBe("1.2.3.0");

    [Test]
    public void Without_an_informational_version_the_assembly_version_is_used() =>
        EntryAssemblyMcpServerVersionSource.Pick(null, new Version(4, 5, 6, 7)).ShouldBe("4.5.6.7");

    [TestCase("")]
    [TestCase(" ")]
    [TestCase("1.0 beta")]
    [TestCase("1.0\u0007")]
    [TestCase("1.0.0-ä")]
    public void A_malformed_server_version_stops_the_start(string version) =>
        Should.Throw<OptionsValidationException>(() => ServerVersion(new FixedVersionSource(AppVersion), options => options.ServerVersion = version))
            .Message.ShouldContain(KcMcpOptions.InvalidServerVersionMessage);

    [Test]
    public void A_server_version_over_50_characters_stops_the_start() =>
        Should.Throw<OptionsValidationException>(() => ServerVersion(new FixedVersionSource(AppVersion), options => options.ServerVersion = new string('1', 51)))
            .Message.ShouldContain(KcMcpOptions.InvalidServerVersionMessage);

    [Test]
    public void A_server_version_of_50_characters_starts() =>
        ServerVersion(new FixedVersionSource(AppVersion), options => options.ServerVersion = new string('1', 50)).ShouldBe(new string('1', 50));

    [Test]
    public void No_readable_version_and_no_option_stops_the_start() =>
        Should.Throw<OptionsValidationException>(() => ServerVersion(new FixedVersionSource(null), _ => { }))
            .Message.ShouldContain(KcMcpOptions.MissingServerVersionMessage);

    [Test]
    public void No_readable_version_with_an_explicit_option_starts() =>
        ServerVersion(new FixedVersionSource(null), options => options.ServerVersion = "1.0.0").ShouldBe("1.0.0");

    private static string? LibraryInformationalVersion() =>
        typeof(CogiArtCommonOptions).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

    private static string ServerVersion(IMcpServerVersionSource source, Action<KcMcpOptions> configure)
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(source)
            .AddCogiArtCommon<TestDbContext>(options =>
            {
                options.Mcp.Enabled = true;
                KcMcpOptionsTests.Valid(options.Mcp);
                options.Mcp.SingleOwner = true;
                configure(options.Mcp);
            })
            .BuildServiceProvider();
        _ = services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        return services.GetRequiredService<IOptions<McpServerOptions>>().Value.ServerInfo!.Version;
    }
}
