// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using System.Xml.Linq;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// <c>--check-key-ring</c> as a server's root calls it: a process of its own (<see cref="KeyRingCheckApp"/>), its whole standard output
/// and its exit code. After every call the folder and the database are as before.
/// </summary>
[TestFixture]
public class KcKeyRingCheckCommandLineTests
{
    private const string ClosedPort = "Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x";
    private const string LinkTable = "CREATE TABLE app_link_source (id int, protected_link_key text)";
    private const string LinkRow = "INSERT INTO app_link_source VALUES (1, 'cipher')";
    private const string KeyFilePattern = "key-*.xml";
    private const string PlainKeyFile = "key-00000000-0000-0000-0000-000000000000.xml";
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(90);

    private string _folder = null!;
    private string _ring = null!;
    private string _certificate = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Directory.CreateTempSubdirectory("kc-key-ring-check-").FullName;
        _ring = Path.Combine(_folder, "ring");
        _certificate = TestKeyRingCertificate.Write(_folder);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public async Task A_ring_with_readable_keys_is_yes_and_asks_no_database()
    {
        WriteKey();

        await ShouldAnswerAsync("yes", 0, Server(ClosedPort));
    }

    [Test]
    public async Task A_ring_with_only_expired_readable_keys_is_yes_and_gets_no_new_one()
    {
        WriteKey();
        foreach (var file in Directory.GetFiles(_ring, KeyFilePattern))
        {
            var key = XDocument.Load(file);
            key.Root!.Element("expirationDate")!.Value = DateTimeOffset.UtcNow.AddDays(-1).ToString("O", CultureInfo.InvariantCulture);
            key.Save(file);
        }

        await ShouldAnswerAsync("yes", 0, Server(ClosedPort));
    }

    [Test]
    public async Task A_ring_of_another_certificate_is_no()
    {
        WriteKey();
        _certificate = TestKeyRingCertificate.Write(Path.Combine(_folder, "other"));

        await ShouldAnswerAsync("no", 1, Server(ClosedPort));
    }

    [Test]
    public async Task A_key_in_the_clear_is_no()
    {
        Directory.CreateDirectory(_ring);
        await File.WriteAllTextAsync(Path.Combine(_ring, PlainKeyFile), "<key><descriptor /></key>");

        await ShouldAnswerAsync("no", 1, Server(ClosedPort));
    }

    [Test]
    public async Task A_certificate_without_its_private_key_is_no_also_for_an_empty_ring()
    {
        _certificate = TestKeyRingCertificate.Write(Path.Combine(_folder, "public"), withPrivateKey: false);

        await ShouldAnswerAsync("no", 1, Server(ClosedPort));
    }

    [Test]
    public async Task A_file_in_place_of_the_folder_is_no()
    {
        await File.WriteAllTextAsync(_ring, "not a folder");

        await ShouldAnswerAsync("no", 1, Server(ClosedPort));
    }

    [Test]
    public async Task A_rule_of_the_app_is_no()
    {
        WriteKey();

        await ShouldAnswerAsync("no", 1, [.. Server(ClosedPort), Argument(KeyRingCheckApp.OwnProblemKey, "true")]);
    }

    [Test]
    public Task A_setup_that_fails_is_no() =>
        ShouldAnswerAsync("no", 1, [.. Server(ClosedPort), Argument(KeyRingCheckApp.BrokenSetupKey, "true")]);

    [TestCase(false)]
    [TestCase(true)]
    public async Task No_key_and_no_database_is_empty(bool withFolder)
    {
        if (withFolder)
        {
            Directory.CreateDirectory(_ring);
        }

        var name = ThrowawayDatabase.NewName();

        await ShouldAnswerAsync("empty", 2, Server(ThrowawayDatabase.On(name)));

        (await ThrowawayDatabase.ExistsAsync(name)).ShouldBeFalse();
    }

    [TestCase("empty", 2)]
    [TestCase("empty", 2, LinkTable)]
    [TestCase("lost", 3, LinkTable, LinkRow)]
    [TestCase("lost", 3, "CREATE TABLE owner_account (id int)", "INSERT INTO owner_account VALUES (1)")]
    public async Task No_key_and_a_database_that_is_not_migrated_is_answered_by_what_it_holds(string word, int code, params string[] statements)
    {
        await using var database = await ThrowawayDatabase.CreateAsync(statements);
        var before = await database.ContentAsync();

        await ShouldAnswerAsync(word, code, Server(database.ConnectionString));

        (await database.ContentAsync()).ShouldBe(before);
    }

    [Test]
    public async Task No_key_and_a_table_without_the_read_right_is_unknown()
    {
        await using var database = await ThrowawayDatabase.CreateAsync(LinkTable, LinkRow);

        await ShouldAnswerAsync("unknown", 4, Server(await database.AsRoleAsync()));
    }

    [TestCase(ClosedPort)]
    [TestCase("")]
    public Task No_key_and_a_database_that_cannot_be_asked_is_unknown(string database) => ShouldAnswerAsync("unknown", 4, Server(database));

    [Test]
    public Task Outside_the_server_mode_the_answer_is_yes() => ShouldAnswerAsync("yes", 0, []);

    [Test]
    public void The_switch_counts_as_the_first_argument_only()
    {
        KcKeyRingCheckCommandLine.IsRequested(["--check-key-ring", "--x=y"]).ShouldBeTrue();
        KcKeyRingCheckCommandLine.IsRequested(["--x=y", "--check-key-ring"]).ShouldBeFalse();
        KcKeyRingCheckCommandLine.IsRequested([]).ShouldBeFalse();
    }

    private string[] Server(string database) =>
    [
        Argument(KeyRingCheckApp.ModeKey, nameof(KcHostingMode.Server)),
        Argument(KeyRingCheckApp.KeyRingKey, _ring),
        Argument(KeyRingCheckApp.CertificateKey, _certificate),
        Argument(KeyRingCheckApp.DatabaseKey, database),
    ];

    private static string Argument(string key, string value) => $"--{key}={value}";

    private async Task ShouldAnswerAsync(string word, int code, string[] settings)
    {
        var before = FolderContent();
        var program = Path.GetFileNameWithoutExtension(Environment.ProcessPath!).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            ? Environment.ProcessPath!
            : "dotnet";
        var start = new ProcessStartInfo(program, [typeof(Program).Assembly.Location, KcKeyRingCheckCommandLine.CheckSwitch, .. settings])
        {
            RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
            WorkingDirectory = _folder,
        };
        using var process = Process.Start(start).ShouldNotBeNull();
        using var deadline = new CancellationTokenSource(Deadline);
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(deadline.Token);
            var error = await process.StandardError.ReadToEndAsync(deadline.Token);
            await process.WaitForExitAsync(deadline.Token);
            (await output).ShouldBe(word + Environment.NewLine);
            process.ExitCode.ShouldBe(code);
            error.ShouldBeEmpty();
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        FolderContent().ShouldBe(before);
    }

    private List<string> FolderContent() => Directory.EnumerateFileSystemEntries(_folder, "*", SearchOption.AllDirectories)
        .Order(StringComparer.Ordinal)
        .Select(path => path + "=" + (File.Exists(path) ? Convert.ToBase64String(File.ReadAllBytes(path)) : string.Empty))
        .ToList();

    private void WriteKey()
    {
        var services = new ServiceCollection().AddLogging();
        KeyRingCheckApp.AddKeyRing(services, _ring, _certificate);
        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IDataProtectionProvider>().CreateProtector("test").Protect("value");
        Directory.GetFiles(_ring, KeyFilePattern).Length.ShouldBe(1);
    }
}
