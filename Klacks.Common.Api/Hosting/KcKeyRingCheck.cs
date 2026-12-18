// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Klacks.Common.Api.Hosting;

/// <summary>
/// The key ring part of the server-mode start check (fail closed). The library never calls <c>AddDataProtection</c>; it reads what the app
/// configured (<see cref="KeyManagementOptions"/> holds exactly the app's <c>PersistKeysTo…</c> and <c>ProtectKeysWith…</c>, no fallback):
/// the key ring must be persisted in a file-system folder that is exactly <see cref="KcHostingOptions.KeyRingPath"/> (absolute; never the
/// default below the user profile), its keys must be encrypted with a certificate (any system) or with DPAPI / DPAPI-NG (Windows only; on
/// Linux the folder alone would be the protection), and no key file already in the folder may lack that encryption (a key written
/// before, in the clear, would stay readable from a copy of the folder). When all of that holds, the start protects and unprotects a probe
/// (<see cref="RoundTripProblems"/>), so a certificate without its private key or a key the app cannot decrypt stops the start instead of
/// every later read. No text names a path's content or a password.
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

    public const string RoundTripPurpose = "Klacks.Common.Hosting.KeyRingCheck";
    public const string RoundTripProblem =
        "The Data Protection key ring failed the start check (a protect/unprotect round trip, then a fresh decryption of every unexpired key in the repository; for example a key ring certificate without its private key, or a key the app cannot decrypt); nothing the app protects could be read back.";

    private const int RoundTripProbeBytes = 32;
    private const string KeyElement = "key";
    private const string ExpirationDateElement = "expirationDate";
    private const string EncryptedSecretName = "encryptedSecret";
    private const string DecryptorTypeAttribute = "decryptorType";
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

    /// <summary>
    /// Protects a random probe with the app's key ring and reads it back (purpose <see cref="RoundTripPurpose"/>; creates the first key
    /// when the ring is empty), then decrypts every unexpired key element of the repository afresh with the decryptor it names: the key
    /// manager keeps the keys it created or read in memory, so only that second read shows a key the next start could not decrypt (e.g.
    /// a certificate without its private key). Run it only when <see cref="FindProblems"/> found none, so a key is never written
    /// unprotected.
    /// </summary>
    /// <param name="services">The app's services (Data Protection provider, key management options, decryptor dependencies)</param>
    /// <param name="now">The current time; expired keys are not read</param>
    public static IReadOnlyList<string> RoundTripProblems(IServiceProvider services, DateTimeOffset now)
    {
        try
        {
            var protector = services.GetRequiredService<IDataProtectionProvider>().CreateProtector(RoundTripPurpose);
            var probe = Convert.ToBase64String(RandomNumberGenerator.GetBytes(RoundTripProbeBytes));
            if (!string.Equals(protector.Unprotect(protector.Protect(probe)), probe, StringComparison.Ordinal))
            {
                return [RoundTripProblem];
            }

            var repository = services.GetRequiredService<IOptions<KeyManagementOptions>>().Value.XmlRepository;
            foreach (var secret in (repository?.GetAllElements() ?? []).Where(element => IsUnexpiredKey(element, now)).SelectMany(EncryptedSecrets))
            {
                Decrypt(secret, services);
            }

            return [];
        }
        catch (Exception exception) when (exception is CryptographicException or InvalidOperationException or IOException
            or UnauthorizedAccessException or FormatException or TypeLoadException)
        {
            return [RoundTripProblem];
        }
    }

    /// <summary>
    /// True when the app persisted its key ring itself (a <c>PersistKeysTo…</c> repository) and does not use the ephemeral provider. Without
    /// it the framework picks a fallback that may keep the keys in memory only, so values protected before a restart cannot be read after it.
    /// </summary>
    /// <param name="services">The app's services</param>
    public static bool IsPersistedByApp(IServiceProvider services) =>
        services.GetService<IDataProtectionProvider>() is not EphemeralDataProtectionProvider
        && services.GetService<IOptions<KeyManagementOptions>>()?.Value.XmlRepository is not null;

    private static bool IsUnexpiredKey(XElement element, DateTimeOffset now) =>
        element.Name.LocalName == KeyElement
        && DateTimeOffset.TryParse(
            element.Elements().FirstOrDefault(child => child.Name.LocalName == ExpirationDateElement)?.Value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var expires)
        && expires > now;

    private static IEnumerable<XElement> EncryptedSecrets(XElement key) =>
        key.Descendants().Where(element => element.Name.LocalName == EncryptedSecretName);

    private static void Decrypt(XElement encryptedSecret, IServiceProvider services)
    {
        var typeName = (string?)encryptedSecret.Attribute(DecryptorTypeAttribute)
            ?? throw new InvalidOperationException(RoundTripProblem);
        var type = Type.GetType(typeName, throwOnError: true)!;
        var decryptor = (IXmlDecryptor)ActivatorUtilities.CreateInstance(services, type);
        decryptor.Decrypt(encryptedSecret.Elements().First());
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
