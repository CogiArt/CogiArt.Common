// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography.X509Certificates;
using System.Xml.Linq;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The server-mode start reads the stored keys before it writes: a refused start leaves the key folder byte for byte as it was; every
/// key that has not expired must be readable; where all keys have expired at least one must be readable; an expired key that cannot
/// be read beside a readable one only warns. Each start is a headless host over the same folder.
/// </summary>
[TestFixture]
public class KeyRingWriteOrderTests
{
    private const string Purpose = "CogiArt.Common.Tests.KeyRingWriteOrder";
    private const string StoredValue = "stored value";
    private const string Password = "key ring test password";
    private const string KeyFilePattern = "key-*.xml";
    private const string UnreadableKeysWarning = "expired key(s) that cannot be read";
    private const string SecretMarker = "<encryptedSecret decryptorType=";
    private const string CipherElement = "CipherValue";
    private const string RelativeDataPathName = "Files";
    private const int OlderDays = 100;
    private const int NewerDays = 50;
    private const int ExpiredDaysAgo = 10;

    private string _folder = null!;
    private string _ring = null!;
    private X509Certificate2 _right = null!;
    private X509Certificate2 _wrong = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"kc-keyring-order-{Guid.NewGuid():N}");
        _ring = Path.Combine(_folder, "ring");
        _right = Certificate("right");
        _wrong = Certificate("wrong");
    }

    [TearDown]
    public void TearDown()
    {
        _right.Dispose();
        _wrong.Dispose();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public async Task A_wrong_certificate_is_refused_without_a_write_and_the_right_one_then_reads_the_old_value()
    {
        var stored = await StartAndProtectAsync(_ring, _right);

        await ShouldBeRefusedUnchangedAsync(_wrong);

        (await StartAndUnprotectAsync(_right, stored)).ShouldBe(StoredValue);
    }

    [Test]
    public async Task With_all_keys_expired_the_right_certificate_starts_and_reads_the_old_value()
    {
        var stored = await StartAndProtectAsync(_ring, _right);
        Expire(_ring);
        var logs = new LogCapture();

        (await StartAndUnprotectAsync(_right, stored, logs)).ShouldBe(StoredValue);

        logs.Messages.ShouldNotContain(message => message.Contains(UnreadableKeysWarning));
    }

    [Test]
    public async Task With_all_keys_expired_a_wrong_certificate_is_refused_without_a_write()
    {
        await StartAndProtectAsync(_ring, _right);
        Expire(_ring);

        await ShouldBeRefusedUnchangedAsync(_wrong);
    }

    [Test]
    public async Task An_empty_key_folder_starts_and_gets_its_first_key()
    {
        Directory.CreateDirectory(_ring);

        await StartAndProtectAsync(_ring, _right);

        Directory.GetFiles(_ring, KeyFilePattern).Length.ShouldBe(1);
    }

    [Test]
    public async Task A_certificate_without_its_private_key_is_refused_before_the_first_key_is_written()
    {
        using var publicOnly = Certificate("public-only", withPrivateKey: false);

        await ShouldBeRefusedUnchangedAsync(publicOnly);

        Directory.Exists(_ring).ShouldBeFalse();
    }

    [Test]
    public async Task A_start_refused_for_another_reason_writes_no_key()
    {
        Directory.CreateDirectory(_ring);

        await Should.ThrowAsync<InvalidOperationException>(async () =>
        {
            using var host = await StartAsync(_ring, _right, hosting: options => options.DataPaths[RelativeDataPathName] = "data/files");
        });

        Snapshot(_ring).ShouldBeEmpty();
    }

    [Test]
    public async Task An_expired_unreadable_key_beside_a_current_one_starts_with_a_warning_without_secrets()
    {
        await AddForeignKeyAsync(_wrong, expired: true);
        await AddForeignKeyAsync(_right, expired: false);
        var ciphers = Ciphers();
        var logs = new LogCapture();

        using (await StartAsync(_ring, _right, logs))
        {
        }

        logs.Messages.Count(message => message.Contains(UnreadableKeysWarning)).ShouldBe(1);
        foreach (var secret in ciphers.Append(Password))
        {
            logs.AllText.ShouldNotContain(text => text.Contains(secret));
        }
    }

    [Test]
    public async Task With_all_keys_expired_a_readable_newest_key_is_enough_and_an_older_unreadable_one_is_warned_about()
    {
        await AddForeignKeyAsync(_wrong, expired: true, createdDaysAgo: OlderDays);
        await AddForeignKeyAsync(_right, expired: true, createdDaysAgo: NewerDays);
        var logs = new LogCapture();

        using (await StartAsync(_ring, _right, logs))
        {
        }

        logs.Messages.Count(message => message.Contains(UnreadableKeysWarning)).ShouldBe(1);
    }

    [Test]
    public async Task With_all_keys_expired_an_unreadable_newest_key_is_refused_without_a_write_although_an_older_one_is_readable()
    {
        await AddForeignKeyAsync(_right, expired: true, createdDaysAgo: OlderDays);
        await AddForeignKeyAsync(_wrong, expired: true, createdDaysAgo: NewerDays);

        await ShouldBeRefusedUnchangedAsync(_right);
    }

    [Test]
    public async Task An_unexpired_unreadable_key_beside_a_readable_one_is_refused_without_a_write()
    {
        await AddForeignKeyAsync(_wrong, expired: false);
        await AddForeignKeyAsync(_right, expired: false);

        await ShouldBeRefusedUnchangedAsync(_right);
    }

    [Test]
    public async Task A_key_file_that_cannot_be_opened_is_refused_without_a_write()
    {
        await StartAndProtectAsync(_ring, _right);
        var before = Snapshot(_ring);

        using (new FileStream(Directory.GetFiles(_ring, KeyFilePattern).Single(), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            await ShouldBeRefusedAsync(_right);
        }

        Snapshot(_ring).ShouldBe(before);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_half_written_key_file_is_refused_without_a_write(bool cutBehindTheSecretMarker)
    {
        await StartAndProtectAsync(_ring, _right);
        var file = Directory.GetFiles(_ring, KeyFilePattern).Single();
        var xml = File.ReadAllText(file);
        var marker = xml.IndexOf(SecretMarker, StringComparison.Ordinal);
        marker.ShouldBeGreaterThan(0);
        var end = cutBehindTheSecretMarker ? xml.IndexOf(CipherElement, marker, StringComparison.Ordinal) : marker;
        end.ShouldBeGreaterThan(0);
        File.WriteAllText(file, xml[..end]);

        await ShouldBeRefusedUnchangedAsync(_right);
    }

    [Test]
    public async Task Without_key_generation_the_check_accepts_one_expired_key_of_the_right_certificate_without_a_write()
    {
        await StartAndProtectAsync(_ring, _right);
        Expire(_ring);
        var before = Snapshot(_ring);

        CheckWithoutKeyGeneration(_right).ShouldBeEmpty();

        Snapshot(_ring).ShouldBe(before);
    }

    [Test]
    public async Task Without_key_generation_the_check_refuses_one_expired_key_of_another_certificate_without_a_write()
    {
        await StartAndProtectAsync(_ring, _right);
        Expire(_ring);
        var before = Snapshot(_ring);

        CheckWithoutKeyGeneration(_wrong).ShouldBe([KcKeyRingCheck.RoundTripProblem]);

        Snapshot(_ring).ShouldBe(before);
    }

    private IReadOnlyList<string> CheckWithoutKeyGeneration(X509Certificate2 certificate)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(_ring)).ProtectKeysWithCertificate(certificate)
            .DisableAutomaticKeyGeneration();
        using var provider = services.BuildServiceProvider();
        return KcKeyRingCheck.RoundTripProblems(provider, DateTimeOffset.UtcNow);
    }

    private X509Certificate2 Certificate(string name, bool withPrivateKey = true) =>
        TestKeyRingCertificate.Load(TestKeyRingCertificate.Write(Path.Combine(_folder, name), Password, withPrivateKey), Password);

    private async Task ShouldBeRefusedAsync(X509Certificate2 certificate) =>
        await Should.ThrowAsync<InvalidOperationException>(async () =>
        {
            using var host = await StartAsync(_ring, certificate);
        });

    private async Task ShouldBeRefusedUnchangedAsync(X509Certificate2 certificate)
    {
        var before = Snapshot(_ring);

        await ShouldBeRefusedAsync(certificate);

        Snapshot(_ring).ShouldBe(before);
    }

    /// <summary>Lets a host of its own write one key under <paramref name="certificate"/> and moves that key into the ring.</summary>
    private async Task AddForeignKeyAsync(X509Certificate2 certificate, bool expired, int createdDaysAgo = OlderDays)
    {
        var source = Path.Combine(_folder, $"source-{Guid.NewGuid():N}");
        await StartAndProtectAsync(source, certificate);
        if (expired)
        {
            Expire(source, createdDaysAgo);
        }

        Directory.CreateDirectory(_ring);
        var file = Directory.GetFiles(source, KeyFilePattern).Single();
        File.Move(file, Path.Combine(_ring, Path.GetFileName(file)));
    }

    private static async Task<string> StartAndProtectAsync(string ring, X509Certificate2 certificate)
    {
        using var host = await StartAsync(ring, certificate);
        return Protector(host).Protect(StoredValue);
    }

    private async Task<string> StartAndUnprotectAsync(X509Certificate2 certificate, string stored, LogCapture? logs = null)
    {
        using var host = await StartAsync(_ring, certificate, logs);
        return Protector(host).Unprotect(stored);
    }

    private static IDataProtector Protector(IHost host) =>
        host.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose);

    private static async Task<IHost> StartAsync(
        string ring, X509Certificate2 certificate, LogCapture? logs = null, Action<KcHostingOptions>? hosting = null)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Production });
        builder.Logging.ClearProviders();
        if (logs is not null)
        {
            builder.Logging.AddProvider(new CapturingLoggerProvider(logs));
        }

        builder.Services.AddDbContext<PreferencesOnlyTestDbContext>(
            options => options.UseNpgsql(HostingStartCheckTests.ClosedDatabase).UseSnakeCaseNamingConvention());
        builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(ring)).ProtectKeysWithCertificate(certificate);
        builder.Services.AddCogiArtCommon<PreferencesOnlyTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Hosting.Mode = KcHostingMode.Server;
            options.Hosting.KeyRingPath = ring;
            hosting?.Invoke(options.Hosting);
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

    private static void Expire(string ring, int createdDaysAgo = OlderDays)
    {
        var past = DateTimeOffset.UtcNow.AddDays(-createdDaysAgo).ToString("O", CultureInfo.InvariantCulture);
        var expired = DateTimeOffset.UtcNow.AddDays(-ExpiredDaysAgo).ToString("O", CultureInfo.InvariantCulture);
        foreach (var file in Directory.GetFiles(ring, KeyFilePattern))
        {
            var document = XDocument.Load(file);
            document.Root!.Element("creationDate")!.Value = past;
            document.Root.Element("activationDate")!.Value = past;
            document.Root.Element("expirationDate")!.Value = expired;
            document.Save(file);
        }
    }

    private List<string> Ciphers() =>
        Directory.GetFiles(_ring, KeyFilePattern)
            .SelectMany(file => XDocument.Load(file).Descendants().Where(element => element.Name.LocalName == CipherElement))
            .Select(element => element.Value.Trim())
            .ToList();

    private static List<string> Snapshot(string ring) =>
        Directory.Exists(ring)
            ? Directory.EnumerateFiles(ring, "*", SearchOption.AllDirectories)
                .Order(StringComparer.Ordinal)
                .Select(file => Path.GetRelativePath(ring, file) + "|" + Convert.ToBase64String(File.ReadAllBytes(file)))
                .ToList()
            : [];
}
