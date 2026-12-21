// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The decision rule of <see cref="KcKeyRingCheck.StateOf(KeyManagementOptions?, bool, Func{KcKeyRingFallback}, bool)"/> per framework
/// fallback and system: a file or registry default counts as persisted, only the in-memory fallback, the ephemeral provider and a missing
/// Data Protection do not; keys count as protected at rest with an encrypting encryptor of the app or the framework's DPAPI default (Windows
/// profile, IIS registry). The fallback is not consulted when the app set a repository.
/// </summary>
[TestFixture]
public class KeyRingStateTests
{
    private static readonly KcKeyRingState Ephemeral = new(Persisted: false, ProtectedAtRest: false);
    private static readonly KcKeyRingState Unprotected = new(Persisted: true, ProtectedAtRest: false);
    private static readonly KcKeyRingState Protected = new(Persisted: true, ProtectedAtRest: true);

    [TestCase(KcKeyRingFallback.UserProfile, true, true, true)]
    [TestCase(KcKeyRingFallback.UserProfile, false, true, false)]
    [TestCase(KcKeyRingFallback.HklmRegistry, true, true, true)]
    [TestCase(KcKeyRingFallback.AzureWebSites, true, true, false)]
    [TestCase(KcKeyRingFallback.AzureWebSites, false, true, false)]
    [TestCase(KcKeyRingFallback.Ephemeral, true, false, false)]
    [TestCase(KcKeyRingFallback.Ephemeral, false, false, false)]
    public void Without_a_repository_of_the_app_the_framework_fallback_decides(KcKeyRingFallback fallback, bool isWindows, bool persisted, bool protectedAtRest) =>
        KcKeyRingCheck.StateOf(new KeyManagementOptions(), ephemeralProvider: false, () => fallback, isWindows)
            .ShouldBe(new KcKeyRingState(persisted, protectedAtRest));

    [Test]
    public void No_data_protection_or_the_ephemeral_provider_is_never_persisted()
    {
        KcKeyRingCheck.StateOf(null, ephemeralProvider: false, () => KcKeyRingFallback.UserProfile, isWindows: true).ShouldBe(Ephemeral);
        KcKeyRingCheck.StateOf(new KeyManagementOptions { XmlRepository = Repository() }, ephemeralProvider: true, NotCalled, isWindows: true)
            .ShouldBe(Ephemeral);
    }

    [Test]
    public void A_repository_of_the_app_is_persisted_and_protected_only_by_an_encrypting_encryptor_of_the_app()
    {
        using var certificate = Certificate();

        KcKeyRingCheck.StateOf(new KeyManagementOptions { XmlRepository = Repository() }, false, NotCalled, isWindows: true).ShouldBe(Unprotected);
        KcKeyRingCheck.StateOf(new KeyManagementOptions { XmlRepository = Repository(), XmlEncryptor = new NullXmlEncryptor() }, false, NotCalled, true)
            .ShouldBe(Unprotected);
        KcKeyRingCheck.StateOf(
                new KeyManagementOptions { XmlRepository = Repository(), XmlEncryptor = new CertificateXmlEncryptor(certificate, NullLoggerFactory.Instance) },
                false,
                NotCalled,
                false)
            .ShouldBe(Protected);
    }

    [Test]
    public void An_encryptor_of_the_app_replaces_the_fallback_encryption()
    {
        using var certificate = Certificate();

        KcKeyRingCheck.StateOf(
                new KeyManagementOptions { XmlEncryptor = new CertificateXmlEncryptor(certificate, NullLoggerFactory.Instance) },
                false,
                () => KcKeyRingFallback.UserProfile,
                isWindows: false)
            .ShouldBe(Protected);
        KcKeyRingCheck.StateOf(new KeyManagementOptions { XmlEncryptor = new NullXmlEncryptor() }, false, () => KcKeyRingFallback.UserProfile, isWindows: true)
            .ShouldBe(Unprotected);
    }

    private static KcKeyRingFallback NotCalled() => throw new InvalidOperationException("The fallback must not be consulted.");

    private static FileSystemXmlRepository Repository() =>
        new(new DirectoryInfo(Path.Combine(Path.GetTempPath(), $"kc-keyring-state-{Guid.NewGuid():N}")), NullLoggerFactory.Instance);

    private static X509Certificate2 Certificate()
    {
        using var rsa = RSA.Create();
        var request = new CertificateRequest("CN=kc-keyring-state", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }
}
