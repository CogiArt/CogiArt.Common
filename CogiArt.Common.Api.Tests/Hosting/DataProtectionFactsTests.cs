// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.Versioning;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// Facts about Data Protection the key ring check relies on (checked on .NET 10): <c>KeyManagementOptions</c> holds exactly what the app
/// configured (no fallback is filled in there: without <c>PersistKeysTo…</c> the repository stays null, without <c>ProtectKeysWith…</c>
/// the encryptor stays null), and a key file names the decryptor of its protection in <c>encryptedSecret/@decryptorType</c> (certificate:
/// <c>EncryptedXmlDecryptor</c>, DPAPI: <c>DpapiXmlDecryptor</c>), while an unprotected key has no <c>encryptedSecret</c>.
/// </summary>
[TestFixture]
public class DataProtectionFactsTests
{
    private const string Purpose = "CogiArt.Common.Tests.KeyRingFacts";
    private const string KeyFilePattern = "key-*.xml";
    private const string EncryptedSecret = "<encryptedSecret";

    private string _folder = null!;

    [SetUp]
    public void SetUp() => _folder = Path.Combine(Path.GetTempPath(), $"kc-keyring-facts-{Guid.NewGuid():N}");

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void Without_persist_or_protect_the_options_hold_neither_repository_nor_encryptor()
    {
        var options = Options(builder => { });

        options.XmlRepository.ShouldBeNull();
        options.XmlEncryptor.ShouldBeNull();
    }

    [Test]
    public void Persisting_to_a_folder_sets_a_file_system_repository_on_exactly_that_folder_and_no_encryptor()
    {
        var options = Options(builder => builder.PersistKeysToFileSystem(new DirectoryInfo(_folder)));

        options.XmlRepository.ShouldBeOfType<FileSystemXmlRepository>().Directory.FullName.ShouldBe(_folder);
        options.XmlEncryptor.ShouldBeNull();
        WriteKey(builder => builder.PersistKeysToFileSystem(new DirectoryInfo(_folder)));
        KeyFiles().ShouldAllBe(text => !text.Contains(EncryptedSecret));
    }

    [Test]
    public void A_certificate_sets_the_certificate_encryptor_and_its_decryptor_in_the_key_file()
    {
        var certificate = TestKeyRingCertificate.Load(TestKeyRingCertificate.Write(Path.Combine(_folder, "cert")));
        var ring = Path.Combine(_folder, "ring");
        void Configure(IDataProtectionBuilder builder) =>
            builder.PersistKeysToFileSystem(new DirectoryInfo(ring)).ProtectKeysWithCertificate(certificate);

        Options(Configure).XmlEncryptor.ShouldBeOfType<CertificateXmlEncryptor>();
        WriteKey(Configure);
        KeyFiles(ring).ShouldAllBe(text => text.Contains(EncryptedSecret) && text.Contains(nameof(EncryptedXmlDecryptor)));
    }

    [Test]
    [Platform("Win")]
    [SupportedOSPlatform("windows")]
    public void Dpapi_sets_the_dpapi_encryptor_and_its_decryptor_in_the_key_file()
    {
        void Configure(IDataProtectionBuilder builder) => builder.PersistKeysToFileSystem(new DirectoryInfo(_folder)).ProtectKeysWithDpapi();

        Options(Configure).XmlEncryptor.ShouldBeOfType<DpapiXmlEncryptor>();
        WriteKey(Configure);
        KeyFiles().ShouldAllBe(text => text.Contains(EncryptedSecret) && text.Contains(nameof(DpapiXmlDecryptor)));
    }

    private static KeyManagementOptions Options(Action<IDataProtectionBuilder> configure)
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

    private IEnumerable<string> KeyFiles(string? folder = null)
    {
        var files = Directory.GetFiles(folder ?? _folder, KeyFilePattern);
        files.ShouldNotBeEmpty();
        return files.Select(File.ReadAllText);
    }
}
