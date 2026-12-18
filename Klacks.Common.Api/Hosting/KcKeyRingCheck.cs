// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;

namespace Klacks.Common.Api.Hosting;

/// <summary>
/// The key ring part of the server-mode start check (fail closed). The library never calls <c>AddDataProtection</c>; it reads what the app
/// configured (<see cref="KeyManagementOptions"/> holds exactly the app's <c>PersistKeysTo…</c> and <c>ProtectKeysWith…</c>, no fallback):
/// the key ring must be persisted in a file-system folder that is exactly <see cref="KcHostingOptions.KeyRingPath"/> (absolute; never the
/// default below the user profile), its keys must be encrypted with a certificate (any system) or with DPAPI / DPAPI-NG (Windows only; on
/// Linux the folder alone would be the protection), and no key file already in the folder may lack that encryption (a key written
/// before, in the clear, would stay readable from a copy of the folder). No text names a path's content or a password.
/// </summary>
public static class KcKeyRingCheck
{
    public const string KeyRingPathMissingProblem =
        "Hosting.KeyRingPath must name the absolute key ring folder of the installation in the server mode.";
    public const string KeyRingNotPersistedProblem =
        "The Data Protection key ring must be persisted to exactly Hosting.KeyRingPath (AddDataProtection().PersistKeysToFileSystem) in the server mode.";
    public const string KeyRingUnprotectedProblem =
        "The Data Protection key ring must be protected in the server mode: ProtectKeysWithCertificate (any system) or ProtectKeysWithDpapi (Windows only).";
    public const string UnprotectedKeyFileProblem =
        "The key ring folder holds a key that is not encrypted with an accepted protection; move it out of the folder (the secrets it protects must then be entered again).";

    private const string KeyFilePattern = "key-*.xml";
    private const string EncryptedSecretElement = "<encryptedSecret";
    private const string DecryptorTypePrefix = "decryptorType=\"";
    private const string Dot = ".";

    /// <param name="hosting">The hosting options (key ring folder)</param>
    /// <param name="keys">The app's Data Protection key management options</param>
    /// <param name="isWindows">True on Windows, where DPAPI is accepted</param>
    public static IReadOnlyList<string> FindProblems(KcHostingOptions hosting, KeyManagementOptions keys, bool isWindows)
    {
        var problems = new List<string>();
        var folder = KcAbsolutePath.IsAbsolute(hosting.KeyRingPath) ? KcPathComparison.Full(hosting.KeyRingPath!) : null;
        if (folder is null)
        {
            problems.Add(KeyRingPathMissingProblem);
        }

        if (keys.XmlRepository is not FileSystemXmlRepository repository
            || (folder is not null && !KcPathComparison.AreSame(repository.Directory.FullName, folder)))
        {
            problems.Add(KeyRingNotPersistedProblem);
        }

        if (!IsAcceptedEncryptor(keys.XmlEncryptor, isWindows))
        {
            problems.Add(KeyRingUnprotectedProblem);
        }

        if (folder is not null && HasUnprotectedKey(folder, isWindows))
        {
            problems.Add(UnprotectedKeyFileProblem);
        }

        return problems;
    }

    private static bool IsAcceptedEncryptor(IXmlEncryptor? encryptor, bool isWindows) => encryptor switch
    {
        CertificateXmlEncryptor => true,
        DpapiXmlEncryptor or DpapiNGXmlEncryptor => isWindows,
        _ => false,
    };

    private static bool HasUnprotectedKey(string folder, bool isWindows)
    {
        if (!Directory.Exists(folder))
        {
            return false;
        }

        string[] accepted = isWindows
            ? [nameof(EncryptedXmlDecryptor), nameof(DpapiXmlDecryptor), nameof(DpapiNGXmlDecryptor)]
            : [nameof(EncryptedXmlDecryptor)];
        return Directory.EnumerateFiles(folder, KeyFilePattern)
            .Select(File.ReadAllText)
            .Any(text => !text.Contains(EncryptedSecretElement, StringComparison.Ordinal)
                || !accepted.Any(decryptor => text.Contains(DecryptorTypePrefix + typeof(EncryptedXmlDecryptor).Namespace + Dot + decryptor, StringComparison.Ordinal)));
    }
}
