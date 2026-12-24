// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The commands of the app's command line run on a built host that is never started, so the start check does not run for them. In the
/// server mode each command reads the key ring first and refuses with its problem, writing nothing into the key folder.
/// </summary>
[TestFixture]
public class CommandKeyRingTests
{
    private const string Purpose = "CogiArt.Common.Tests.CommandKeyRing";
    private const string WayOut = "Restore the key ring certificate or the key folder from the backup and delete nothing.";

    private string _folder = null!;
    private string _ring = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"kc-command-keyring-{Guid.NewGuid():N}");
        _ring = Path.Combine(_folder, "ring");
        using var provider = Services("right");
        provider.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Protect(Purpose);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [TestCase(KcOwnerCommandLine.ResetSwitch)]
    [TestCase(KcOwnerCommandLine.SetupLinkSwitch)]
    public async Task The_owner_commands_refuse_a_wrong_certificate(string command) =>
        await ShouldRefuseAsync(async (services, error) =>
            (await KcOwnerCommandLine.RunAsync(services, [command], TextWriter.Null, error)).ShouldBe(KcOwnerCommandLine.FailedExitCode));

    [Test]
    public async Task The_pairing_commands_refuse_a_wrong_certificate() =>
        await ShouldRefuseAsync(async (services, error) =>
            (await KcPairingCommandLine.RunAsync(
                services, [KcPairingCommandLine.DisconnectAllSwitch], TextReader.Null, TextWriter.Null, error,
                inputIsRedirected: false, outputIsPipe: false)).ShouldBe(KcPairingCommandLine.FailedExitCode));

    [Test]
    public async Task The_app_token_commands_refuse_a_wrong_certificate() =>
        await ShouldRefuseAsync(async (services, error) =>
            (await KcAppTokenCommandLine.RunAsync(
                services, [KcAppTokenCommandLine.Switch, KcAppTokenCommandLine.RevokeAllVerb], TextWriter.Null, error, outputIsPipe: false))
                .ShouldBe(KcAppTokenCommandLine.FailedExitCode));

    [Test]
    public async Task The_app_connection_commands_refuse_a_wrong_certificate() =>
        await ShouldRefuseAsync(async (services, error) =>
            (await KcAppConnectionCommandLine.RunAsync(
                services, [KcAppConnectionCommandLine.Switch, KcAppConnectionCommandLine.SeparateAllVerb], TextReader.Null, TextWriter.Null,
                error, inputIsRedirected: true)).ShouldBe(KcAppConnectionCommandLine.FailedExitCode));

    private async Task ShouldRefuseAsync(Func<IServiceProvider, TextWriter, Task> run)
    {
        var before = Snapshot();
        await using var services = Services("wrong");
        using var error = new StringWriter();

        await run(services, error);

        error.ToString().ShouldContain(KcKeyRingCheck.RoundTripProblem);
        error.ToString().ShouldContain(WayOut);
        Snapshot().ShouldBe(before);
    }

    private ServiceProvider Services(string certificateName)
    {
        var folder = Path.Combine(_folder, certificateName);
        var certificate = TestKeyRingCertificate.Load(TestKeyRingCertificate.Write(folder));
        var services = new ServiceCollection().AddLogging();
        services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(_ring)).ProtectKeysWithCertificate(certificate);
        services.Configure<CogiArtCommonOptions>(options =>
        {
            options.Hosting.Mode = KcHostingMode.Server;
            options.Hosting.KeyRingPath = _ring;
        });
        return services.BuildServiceProvider();
    }

    private List<string> Snapshot() =>
        Directory.EnumerateFiles(_ring, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(file => Path.GetRelativePath(_ring, file) + "|" + Convert.ToBase64String(File.ReadAllBytes(file)))
            .ToList();
}
