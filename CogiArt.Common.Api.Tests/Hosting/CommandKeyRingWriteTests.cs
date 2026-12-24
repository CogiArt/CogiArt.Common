// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.McpClient;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// A fully registered command that reads a stored secret, run with a wrong key ring certificate: the key folder stays byte for byte as
/// it was. The connection is stored first with the right certificate; then <c>--app-connection tools</c>, which opens the stored token,
/// runs in the server mode with another certificate. Only the folder is compared.
/// </summary>
[TestFixture]
[NonParallelizable]
public class CommandKeyRingWriteTests
{
    private const string App = "peer";
    private const string Token = "peer_token_first_AAAA";
    private const int TokenDays = 90;

    private string _folder = null!;
    private string _ring = null!;
    private McpPeerHost _peer = null!;
    private ManualTimeProvider _time = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"kc-command-write-{Guid.NewGuid():N}");
        _ring = Path.Combine(_folder, "ring");
        _peer = await McpPeerHost.StartAsync(Token);
        _peer.Tools = [McpPeerHost.ReadTool("Lists."), McpPeerHost.WriteTool()];
        _time = new ManualTimeProvider(new DateTimeOffset(2026, 12, 18, 9, 0, 0, TimeSpan.Zero));
    }

    [TearDown]
    public async Task TearDown()
    {
        await _peer.DisposeAsync();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public async Task A_command_that_opens_a_stored_secret_writes_no_key_under_a_wrong_certificate()
    {
        var line = McpAppTokenLine.Write(Guid.NewGuid(), Token, _time.GetUtcNow().UtcDateTime.AddDays(TokenDays));
        await using (var right = Services("right"))
        {
            (await RunAsync(right, line, KcAppConnectionCommandLine.PairVerb, App, _peer.BaseUrl))
                .ShouldBe(KcAppConnectionCommandLine.SucceededExitCode);
        }

        var before = Snapshot();
        before.ShouldHaveSingleItem();

        await using (var wrong = Services("wrong"))
        {
            var hosting = wrong.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Hosting;
            hosting.Mode = KcHostingMode.Server;
            hosting.KeyRingPath = _ring;
            await RunAsync(wrong, string.Empty, KcAppConnectionCommandLine.ToolsVerb, App);
        }

        Snapshot().ShouldBe(before);
    }

    private ServiceProvider Services(string certificateName)
    {
        var certificate = TestKeyRingCertificate.Load(TestKeyRingCertificate.Write(Path.Combine(_folder, certificateName)));
        return McpClientServices.Build(
            _time,
            options => options.AppPartners = [new KcMcpClientAppPartner(App, "Peer app", McpPeerHost.ServerName, [McpPeerHost.ReadToolName])],
            services => services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(_ring)).ProtectKeysWithCertificate(certificate));
    }

    private static async Task<int> RunAsync(IServiceProvider services, string input, params string[] verb)
    {
        using var error = new StringWriter();
        return await KcAppConnectionCommandLine.RunAsync(
            services, [KcAppConnectionCommandLine.Switch, .. verb], new StringReader(input), TextWriter.Null, error, inputIsRedirected: true);
    }

    private List<string> Snapshot() =>
        Directory.EnumerateFiles(_ring, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(file => Path.GetRelativePath(_ring, file) + "|" + Convert.ToBase64String(File.ReadAllBytes(file)))
            .ToList();
}
