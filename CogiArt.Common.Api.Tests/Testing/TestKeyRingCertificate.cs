// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// A self-signed RSA certificate for key ring tests, written as PKCS#12 into a folder (with or without its private key), and loaded
/// back the way an app loads its key ring certificate.
/// </summary>
internal static class TestKeyRingCertificate
{
    private const int KeySize = 2048;
    private const int ValidYears = 2;
    private const string SubjectName = "CN=key ring test";
    private const string FileName = "keyring.pfx";

    internal static string Write(string folder, string? password = null, bool withPrivateKey = true)
    {
        Directory.CreateDirectory(folder);
        using var certificate = Create();
        var path = Path.Combine(folder, FileName);
        var bytes = withPrivateKey
            ? certificate.Export(X509ContentType.Pkcs12, password)
            : X509CertificateLoader.LoadCertificate(certificate.Export(X509ContentType.Cert)).Export(X509ContentType.Pkcs12, password);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    internal static X509Certificate2 Load(string path, string? password = null) =>
        X509CertificateLoader.LoadPkcs12FromFile(path, password, X509KeyStorageFlags.EphemeralKeySet);

    private static X509Certificate2 Create()
    {
        using var key = RSA.Create(KeySize);
        var request = new CertificateRequest(SubjectName, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(ValidYears));
    }
}
