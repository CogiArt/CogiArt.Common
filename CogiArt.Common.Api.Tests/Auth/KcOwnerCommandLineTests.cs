// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The owner commands of the app's command line: they run only when the first argument is the switch; <c>--reset-owner</c> alone changes
/// nothing and tells whether an owner exists; with <c>--confirm</c> it deletes the setup code file first and then resets; <c>--setup-link</c>
/// prints the setup link from the code file (never to the log) or says that no setup is open.
/// </summary>
[TestFixture]
[NonParallelizable]
public class KcOwnerCommandLineTests
{
    private string _folder = null!;
    private string _file = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _folder = Path.Combine(Path.GetTempPath(), "kc-owner-cli-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        _file = Path.Combine(_folder, "setup-code.txt");
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void Only_the_first_argument_starts_a_command()
    {
        KcOwnerCommandLine.IsRequested(["--reset-owner"]).ShouldBeTrue();
        KcOwnerCommandLine.IsRequested(["--setup-link"]).ShouldBeTrue();
        KcOwnerCommandLine.IsRequested(["--urls", "x", "--reset-owner"]).ShouldBeFalse();
        KcOwnerCommandLine.IsRequested([]).ShouldBeFalse();
    }

    [Test]
    public async Task Reset_without_confirmation_changes_nothing()
    {
        await AddOwnerAsync();
        await using var provider = Provider();
        var output = new StringWriter();

        var exit = await KcOwnerCommandLine.RunAsync(provider, ["--reset-owner"], output, new StringWriter());

        exit.ShouldBe(0);
        output.ToString().ShouldContain("An owner exists");
        output.ToString().ShouldContain("--confirm");
        output.ToString().ShouldContain("remove this app in the source app's list");
        await using var context = TestDatabase.CreateAuthContext();
        (await context.Set<OwnerAccount>().CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_confirmed_reset_deletes_the_code_file_and_the_owner()
    {
        await AddOwnerAsync();
        File.WriteAllText(_file, "ABCD-EFGH-JKLM-NPQR");
        await using var provider = Provider();
        var output = new StringWriter();

        var exit = await KcOwnerCommandLine.RunAsync(provider, ["--reset-owner", "--confirm"], output, new StringWriter());

        exit.ShouldBe(0);
        File.Exists(_file).ShouldBeFalse();
        output.ToString().ShouldContain("removed");
        output.ToString().ShouldContain("remove this app in the source app's list");
        await using var context = TestDatabase.CreateAuthContext();
        (await context.Set<OwnerAccount>().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_setup_link_is_printed_from_the_code_file()
    {
        File.WriteAllText(_file, "ABCD-EFGH-JKLM-NPQR");
        await using var provider = Provider(KcHostingMode.Server);
        var output = new StringWriter();

        (await KcOwnerCommandLine.RunAsync(provider, ["--setup-link"], output, new StringWriter())).ShouldBe(0);

        output.ToString().ShouldContain("https://app.example.org/setup#code=ABCD-EFGH-JKLM-NPQR");
    }

    [Test]
    public async Task Without_an_open_setup_the_link_command_says_so()
    {
        await using var provider = Provider();
        var error = new StringWriter();

        (await KcOwnerCommandLine.RunAsync(provider, ["--setup-link"], new StringWriter(), error)).ShouldBe(1);

        error.ToString().ShouldContain("No setup code");
    }

    private ServiceProvider Provider(KcHostingMode mode = KcHostingMode.Local)
    {
        var services = new ServiceCollection().AddLogging();
        var dataProtection = services.AddDataProtection();
        var keyRing = Path.Combine(_folder, "keyring");
        if (mode == KcHostingMode.Server)
        {
            var certificate = TestKeyRingCertificate.Load(TestKeyRingCertificate.Write(Path.Combine(_folder, "certificate")));
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keyRing)).ProtectKeysWithCertificate(certificate);
        }

        services.AddDbContext<AuthTestDbContext>(options => options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        services.AddCogiArtCommon<AuthTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Llm.Enabled = true;
            options.Llm.SecretPurpose = "test-llm";
            options.Mcp.Enabled = true;
            options.Mcp.SingleOwner = true;
            CogiArt.Common.Api.Tests.Mcp.KcMcpOptionsTests.Valid(options.Mcp);
            options.Hosting.Mode = mode;
            options.Hosting.KeyRingPath = keyRing;
            options.Hosting.PublicOrigin = "https://app.example.org";
            options.Auth.Enabled = true;
            options.Auth.RequireSetupCode = true;
            options.Auth.SetupCodeFile = _file;
            KcAuthOptionsTests.Valid(options.Auth);
        });
        return services.BuildServiceProvider();
    }

    private static async Task AddOwnerAsync()
    {
        await using var context = TestDatabase.CreateAuthContext();
        context.Add(new OwnerAccount { Id = 1, PasswordHash = "hash", CreatedUtc = DateTime.UtcNow, PasswordChangedUtc = DateTime.UtcNow });
        await context.SaveChangesAsync();
    }
}