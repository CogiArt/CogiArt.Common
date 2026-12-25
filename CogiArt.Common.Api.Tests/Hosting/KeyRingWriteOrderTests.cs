// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography.X509Certificates;
using System.Xml.Linq;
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
    private const string UnreadableKeysWarning = "key(s) that cannot be read";
    private const string SecretMarker = "<encryptedSecret decryptorType=";
    private const string CipherElement = "CipherValue";
    private const string RelativeDataPathName = "Files";
    private const int OlderDays = 100;
    private const int NewerDays = 50;
    private const int ExpiredDaysAgo = 10;
    private const int RevokedUpToDaysAgo = 1;
    private const string RevocationReason = "test";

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

    [Test]
    public async Task A_revoked_unreadable_key_beside_a_current_one_starts_with_a_warning()
    {
        await AddForeignKeyAsync(_wrong, expired: false);
        var revoked = KeyIds().Single();
        await AddForeignKeyAsync(_right, expired: false);
        WithKeyManager(keys => keys.RevokeKey(revoked, RevocationReason));
        var logs = new LogCapture();

        using (await StartAsync(_ring, _right, logs))
        {
        }

        logs.Messages.Count(message => message.Contains(UnreadableKeysWarning)).ShouldBe(1);
    }

    [Test]
    public async Task Keys_revoked_up_to_a_date_need_not_be_readable()
    {
        await AddForeignKeyAsync(_wrong, expired: false, createdDaysAgo: OlderDays);
        await AddForeignKeyAsync(_right, expired: false);
        WithKeyManager(keys => keys.RevokeAllKeys(DateTimeOffset.UtcNow.AddDays(-RevokedUpToDaysAgo), RevocationReason));
        var logs = new LogCapture();

        using (await StartAsync(_ring, _right, logs))
        {
        }

        logs.Messages.Count(message => message.Contains(UnreadableKeysWarning)).ShouldBe(1);
    }

    [Test]
    public async Task With_all_keys_revoked_a_readable_newest_key_is_enough()
    {
        await AddForeignKeyAsync(_wrong, expired: false, createdDaysAgo: OlderDays);
        await AddForeignKeyAsync(_right, expired: false, createdDaysAgo: NewerDays);
        WithKeyManager(keys => keys.RevokeAllKeys(DateTimeOffset.UtcNow, RevocationReason));
        var logs = new LogCapture();

        using (await StartAsync(_ring, _right, logs))
        {
        }

        logs.Messages.Count(message => message.Contains(UnreadableKeysWarning)).ShouldBe(1);
    }

    [Test]
    public async Task With_all_keys_revoked_an_unreadable_newest_key_is_refused_without_a_write()
    {
        await AddForeignKeyAsync(_right, expired: false, createdDaysAgo: OlderDays);
        await AddForeignKeyAsync(_wrong, expired: false, createdDaysAgo: NewerDays);
        WithKeyManager(keys => keys.RevokeAllKeys(DateTimeOffset.UtcNow, RevocationReason));

        await ShouldBeRefusedUnchangedAsync(_right);
    }

    [Test]
    public async Task Without_key_generation_the_check_accepts_a_revoked_key_of_the_right_certificate_without_a_write()
    {
        await StartAndProtectAsync(_ring, _right);
        WithKeyManager(keys => keys.RevokeAllKeys(DateTimeOffset.UtcNow, RevocationReason));
        var before = Snapshot(_ring);

        CheckWithoutKeyGeneration(_right).ShouldBeEmpty();

        Snapshot(_ring).ShouldBe(before);
    }

    [Test]
    public async Task After_a_certificate_change_the_old_certificate_reads_and_the_new_one_is_for_writing()
    {
        var stored = await StartAndProtectAsync(_ring, _wrong);
        var logs = new LogCapture();

        using (var host = await StartAsync(_ring, _right, logs, readers: [_wrong]))
        {
            Protector(host).Unprotect(stored).ShouldBe(StoredValue);
        }

        logs.Messages.ShouldNotContain(message => message.Contains(UnreadableKeysWarning));
    }

    [Test]
    public async Task After_a_certificate_change_without_the_old_certificate_the_start_is_refused_without_a_write()
    {
        await StartAndProtectAsync(_ring, _wrong);

        await ShouldBeRefusedUnchangedAsync(_right);
    }

    private List<Guid> KeyIds() =>
        Directory.GetFiles(_ring, KeyFilePattern).Select(file => Guid.Parse(XDocument.Load(file).Root!.Attribute("id")!.Value)).ToList();

    private void WithKeyManager(Action<IKeyManager> act)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(_ring)).ProtectKeysWithCertificate(_right);
        using var provider = services.BuildServiceProvider();
        act(provider.GetRequiredService<IKeyManager>());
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
    private async Task AddForeignKeyAsync(X509Certificate2 certificate, bool expired, int? createdDaysAgo = null)
    {
        var source = Path.Combine(_folder, $"source-{Guid.NewGuid():N}");
        await StartAndProtectAsync(source, certificate);
        if (expired)
        {
            Expire(source, createdDaysAgo ?? OlderDays);
        }
        else if (createdDaysAgo is { } days)
        {
            Backdate(source, days);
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
        string ring, X509Certificate2 certificate, LogCapture? logs = null, Action<KcHostingOptions>? hosting = null,
        X509Certificate2[]? readers = null)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Production });
        builder.Logging.ClearProviders();
        if (logs is not null)
        {
            builder.Logging.AddProvider(new CapturingLoggerProvider(logs));
        }

        builder.Services.AddDbContext<PreferencesOnlyTestDbContext>(
            options => options.UseNpgsql(HostingStartCheckTests.ClosedDatabase).UseSnakeCaseNamingConvention());
        var dataProtection = builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(ring))
            .ProtectKeysWithCertificate(certificate);
        if (readers is not null)
        {
            dataProtection.UnprotectKeysWithAnyCertificate(readers);
        }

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
        Backdate(ring, createdDaysAgo);
        SetDate(ring, "expirationDate", ExpiredDaysAgo);
    }

    private static void Backdate(string ring, int createdDaysAgo)
    {
        SetDate(ring, "creationDate", createdDaysAgo);
        SetDate(ring, "activationDate", createdDaysAgo);
    }

    private static void SetDate(string ring, string element, int daysAgo)
    {
        var date = DateTimeOffset.UtcNow.AddDays(-daysAgo).ToString("O", CultureInfo.InvariantCulture);
        foreach (var file in Directory.GetFiles(ring, KeyFilePattern))
        {
            var document = XDocument.Load(file);
            document.Root!.Element(element)!.Value = date;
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
