// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.Versioning;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The key ring and data-path rules of the server mode: the key ring persisted to exactly <c>KeyRingPath</c> and protected by a
/// certificate (any system) or DPAPI (Windows only), no unprotected key file in the folder; data paths required, absolute and outside the
/// app's folders. A headless host in the server mode refuses to start on them and starts once they are in order. The local mode is not
/// checked.
/// </summary>
[TestFixture]
public class KeyRingAndDataPathCheckTests
{
    private const string Purpose = "CogiArt.Common.Tests.KeyRingCheck";
    private const string FilesName = "Files";

    private string _folder = null!;

    [SetUp]
    public void SetUp() => _folder = Path.Combine(Path.GetTempPath(), $"kc-keyring-check-{Guid.NewGuid():N}");

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void A_ring_persisted_to_the_folder_and_protected_by_a_certificate_has_no_problem_on_any_system()
    {
        var ring = Path.Combine(_folder, "ring");
        var keys = Keys(builder => builder.PersistKeysToFileSystem(new DirectoryInfo(ring)).ProtectKeysWithCertificate(Certificate()));

        KcKeyRingCheck.FindProblems(Hosting(ring), keys, isWindows: false).ShouldBeEmpty();
        KcKeyRingCheck.FindProblems(Hosting(ring + Path.DirectorySeparatorChar), keys, isWindows: true).ShouldBeEmpty();
    }

    [Test]
    [Platform("Win")]
    [SupportedOSPlatform("windows")]
    public void Dpapi_is_accepted_on_windows_only()
    {
        var keys = Keys(builder => builder.PersistKeysToFileSystem(new DirectoryInfo(_folder)).ProtectKeysWithDpapi());

        KcKeyRingCheck.FindProblems(Hosting(_folder), keys, isWindows: true).ShouldBeEmpty();
        KcKeyRingCheck.FindProblems(Hosting(_folder), keys, isWindows: false).ShouldBe([KcKeyRingCheck.KeyRingUnprotectedProblem]);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("keyring")]
    public void A_missing_or_relative_key_ring_path_stops_the_start(string? path)
    {
        var keys = Keys(builder => builder.PersistKeysToFileSystem(new DirectoryInfo(_folder)).ProtectKeysWithCertificate(Certificate()));

        KcKeyRingCheck.FindProblems(Hosting(path), keys, isWindows: false).ShouldContain(KcKeyRingCheck.KeyRingPathMissingProblem);
    }

    [Test]
    public void A_ring_that_is_not_persisted_or_persisted_elsewhere_stops_the_start()
    {
        var certificate = Certificate();

        KcKeyRingCheck.FindProblems(Hosting(_folder), Keys(builder => builder.ProtectKeysWithCertificate(certificate)), false)
            .ShouldBe([KcKeyRingCheck.KeyRingNotPersistedProblem]);
        KcKeyRingCheck.FindProblems(
                Hosting(_folder),
                Keys(builder => builder.PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(_folder, "other"))).ProtectKeysWithCertificate(certificate)),
                false)
            .ShouldBe([KcKeyRingCheck.KeyRingNotPersistedProblem]);
    }

    [Test]
    public void An_unprotected_ring_stops_the_start()
    {
        var keys = Keys(builder => builder.PersistKeysToFileSystem(new DirectoryInfo(_folder)));

        KcKeyRingCheck.FindProblems(Hosting(_folder), keys, isWindows: true).ShouldBe([KcKeyRingCheck.KeyRingUnprotectedProblem]);
    }

    [Test]
    public void A_clear_key_file_left_in_the_folder_stops_the_start_even_with_a_certificate_now()
    {
        WriteKey(builder => builder.PersistKeysToFileSystem(new DirectoryInfo(_folder)));
        var keys = Keys(builder => builder.PersistKeysToFileSystem(new DirectoryInfo(_folder)).ProtectKeysWithCertificate(Certificate()));

        KcKeyRingCheck.FindProblems(Hosting(_folder), keys, isWindows: true).ShouldBe([KcKeyRingCheck.UnprotectedKeyFileProblem]);
    }

    [Test]
    [Platform("Win")]
    [SupportedOSPlatform("windows")]
    public void A_dpapi_key_file_counts_as_unprotected_where_dpapi_is_not_accepted()
    {
        WriteKey(builder => builder.PersistKeysToFileSystem(new DirectoryInfo(_folder)).ProtectKeysWithDpapi());
        var keys = Keys(builder => builder.PersistKeysToFileSystem(new DirectoryInfo(_folder)).ProtectKeysWithCertificate(Certificate()));

        KcKeyRingCheck.FindProblems(Hosting(_folder), keys, isWindows: true).ShouldBeEmpty();
        KcKeyRingCheck.FindProblems(Hosting(_folder), keys, isWindows: false).ShouldBe([KcKeyRingCheck.UnprotectedKeyFileProblem]);
    }

    [Test]
    public void Data_paths_must_be_set_absolute_and_outside_the_app_folders()
    {
        var app = Path.Combine(_folder, "app");
        var hosting = Hosting(Path.Combine(_folder, "ring"));
        hosting.RequiredDataPaths = [FilesName, "UploadTemp"];
        hosting.DataPaths[FilesName] = Path.Combine(_folder, "files");
        hosting.DataPaths["UploadTemp"] = " ";
        hosting.DataPaths["Relative"] = "data/x";
        hosting.DataPaths["Inside"] = Path.Combine(app, "data");

        KcDataPathCheck.FindProblems(hosting, [app]).ShouldBe(
        [
            KcDataPathCheck.Problem(KcDataPathCheck.MissingDataPathProblemFormat, "UploadTemp"),
            KcDataPathCheck.Problem(KcDataPathCheck.RelativeDataPathProblemFormat, "Relative"),
            KcDataPathCheck.Problem(KcDataPathCheck.DataPathInsideAppProblemFormat, "Inside"),
        ]);
    }

    [Test]
    public void The_key_ring_inside_the_app_folder_or_the_app_folder_itself_stops_the_start()
    {
        var app = Path.Combine(_folder, "app");

        KcDataPathCheck.FindProblems(Hosting(Path.Combine(app, "keyring")), [app]).ShouldBe([KcDataPathCheck.KeyRingInsideAppProblem]);
        KcDataPathCheck.FindProblems(Hosting(app), [app + Path.DirectorySeparatorChar]).ShouldBe([KcDataPathCheck.KeyRingInsideAppProblem]);
        KcDataPathCheck.FindProblems(Hosting(Path.Combine(_folder, "app-data")), [app]).ShouldBeEmpty();
    }

    [Test]
    public async Task A_headless_server_host_refuses_an_unprotected_ring_and_starts_with_a_protected_one()
    {
        var ring = Path.Combine(_folder, "ring");

        var failure = await Should.ThrowAsync<InvalidOperationException>(
            () => StartHeadlessAsync(ring, builder => builder.PersistKeysToFileSystem(new DirectoryInfo(ring))));
        failure.Message.ShouldContain(KcKeyRingCheck.KeyRingUnprotectedProblem);

        var certificate = Certificate();
        using var host = await StartHeadlessAsync(
            ring, builder => builder.PersistKeysToFileSystem(new DirectoryInfo(ring)).ProtectKeysWithCertificate(certificate));
    }

    [Test]
    public async Task A_headless_local_host_is_not_checked()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Production });
        builder.Logging.ClearProviders();
        builder.Services.AddDbContext<PreferencesOnlyTestDbContext>(
            options => options.UseNpgsql(HostingStartCheckTests.ClosedDatabase).UseSnakeCaseNamingConvention());
        builder.Services.AddCogiArtCommon<PreferencesOnlyTestDbContext>(options => options.Speech.Enabled = false);
        using var host = builder.Build();

        await host.StartAsync();
        await host.StopAsync();
    }

    private async Task<IHost> StartHeadlessAsync(string ring, Action<IDataProtectionBuilder> dataProtection)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Production });
        builder.Logging.ClearProviders();
        builder.Services.AddDbContext<PreferencesOnlyTestDbContext>(
            options => options.UseNpgsql(HostingStartCheckTests.ClosedDatabase).UseSnakeCaseNamingConvention());
        dataProtection(builder.Services.AddDataProtection());
        builder.Services.AddCogiArtCommon<PreferencesOnlyTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Hosting.Mode = KcHostingMode.Server;
            options.Hosting.KeyRingPath = ring;
        });
        var host = builder.Build();
        try
        {
            await host.StartAsync();
            return host;
        }
        catch
        {
            host.Dispose();
            throw;
        }
    }

    private System.Security.Cryptography.X509Certificates.X509Certificate2 Certificate() =>
        TestKeyRingCertificate.Load(TestKeyRingCertificate.Write(Path.Combine(_folder, "cert")));

    private static KcHostingOptions Hosting(string? keyRing) => new() { Mode = KcHostingMode.Server, KeyRingPath = keyRing };

    private static KeyManagementOptions Keys(Action<IDataProtectionBuilder> configure)
    {
        var services = new ServiceCollection().AddLogging();
        configure(services.AddDataProtection());
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<KeyManagementOptions>>().Value;
    }

    private static void WriteKey(Action<IDataProtectionBuilder> configure)
    {
        var services = new ServiceCollection().AddLogging();
        configure(services.AddDataProtection());
        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Protect("x");
    }
}
