// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The commands of the app's command line run on a built host that is never started, so the start check does not run for them. In the
/// server mode every command of <see cref="CommandSwitches.Cases"/>, run with a wrong key ring certificate, refuses with the ring's
/// problem and leaves the key folder and every table of the database as they were.
/// </summary>
[TestFixture]
[Category("Integration")]
[NonParallelizable]
public class CommandKeyRingTests
{
    private const string Purpose = "CogiArt.Common.Tests.CommandKeyRing";
    private const string WayOut = "Restore the key ring certificate or the key folder from the backup and delete nothing.";
    private const int RefusedExitCode = 1;
    private const string TableNames = "SELECT quote_ident(tablename) FROM pg_tables WHERE schemaname = 'public' ORDER BY 1";
    private const string TableContent = "SELECT coalesce(md5(string_agg(entry::text, ',' ORDER BY entry::text)), '') FROM {0} AS entry";

    private string _folder = null!;
    private string _ring = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await using (var context = TestDatabase.CreateAuthContext())
        {
            context.Add(new OwnerAccount { Id = 1, PasswordHash = "hash", CreatedUtc = DateTime.UtcNow, PasswordChangedUtc = DateTime.UtcNow });
            await context.SaveChangesAsync();
        }

        _folder = Path.Combine(Path.GetTempPath(), $"kc-command-keyring-{Guid.NewGuid():N}");
        _ring = Path.Combine(_folder, "ring");
        var services = new ServiceCollection().AddLogging();
        services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(_ring)).ProtectKeysWithCertificate(Certificate("right"));
        await using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Protect(Purpose);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [TestCaseSource(typeof(CommandSwitches), nameof(CommandSwitches.CaseNames))]
    public async Task A_command_refuses_a_wrong_certificate_and_changes_nothing(string name)
    {
        var command = CommandSwitches.Cases.Single(candidate => candidate.Name == name);
        var keys = KeyFolder();
        var rows = await DatabaseAsync();
        await using var services = WrongServices();
        using var error = new StringWriter();

        var exitCode = await command.Run(services, error);

        error.ToString().ShouldContain(KcKeyRingCheck.RoundTripProblem);
        error.ToString().ShouldContain(WayOut);
        exitCode.ShouldBe(RefusedExitCode);
        KeyFolder().ShouldBe(keys);
        (await DatabaseAsync()).ShouldBe(rows);
    }

    private System.Security.Cryptography.X509Certificates.X509Certificate2 Certificate(string name) =>
        TestKeyRingCertificate.Load(TestKeyRingCertificate.Write(Path.Combine(_folder, name)));

    private ServiceProvider WrongServices()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(_ring)).ProtectKeysWithCertificate(Certificate("wrong"));
        services.AddDbContext<AuthTestDbContext>(options => options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        services.AddCogiArtCommon<AuthTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Llm.Enabled = true;
            options.Llm.SecretPurpose = "test-llm";
            options.Mcp.Enabled = true;
            options.Mcp.SingleOwner = true;
            KcMcpOptionsTests.Valid(options.Mcp);
            options.Hosting.Mode = KcHostingMode.Server;
            options.Hosting.KeyRingPath = _ring;
            options.Hosting.PublicOrigin = "https://app.example.org";
            options.Auth.Enabled = true;
            options.Auth.RequireSetupCode = true;
            options.Auth.SetupCodeFile = Path.Combine(_folder, "setup-code.txt");
            KcAuthOptionsTests.Valid(options.Auth);
        });
        return services.BuildServiceProvider();
    }

    private List<string> KeyFolder() =>
        Directory.EnumerateFiles(_ring, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(file => Path.GetRelativePath(_ring, file) + "|" + Convert.ToBase64String(File.ReadAllBytes(file)))
            .ToList();

    private static async Task<List<string>> DatabaseAsync()
    {
        await using var connection = new NpgsqlConnection(TestDatabase.ConnectionString);
        await connection.OpenAsync();
        var tables = new List<string>();
        await using (var list = new NpgsqlCommand(TableNames, connection))
        await using (var reader = await list.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }
        }

        var content = new List<string>();
        foreach (var table in tables)
        {
            await using var hash = new NpgsqlCommand(string.Format(System.Globalization.CultureInfo.InvariantCulture, TableContent, table), connection);
            content.Add($"{table}|{await hash.ExecuteScalarAsync()}");
        }

        return content;
    }
}
