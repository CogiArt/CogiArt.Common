// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The key ring part of the server-mode start check (fail closed). The library never calls <c>AddDataProtection</c>; it reads what the app
/// configured (<see cref="KeyManagementOptions"/> holds exactly the app's <c>PersistKeysTo…</c> and <c>ProtectKeysWith…</c>, no fallback):
/// the key ring must be persisted in a file-system folder that is exactly <see cref="KcHostingOptions.KeyRingPath"/> (absolute; never the
/// default below the user profile), its keys must be encrypted with a certificate (any system) or with DPAPI / DPAPI-NG (Windows only; on
/// Linux the folder alone would be the protection), and no key file already in the folder may lack that encryption (a key written
/// before, in the clear, would stay readable from a copy of the folder). When all of that holds, the start first reads the stored keys
/// (<see cref="ReadStoredKeys"/>, writes nothing) and only then protects and unprotects a probe (<see cref="ProbeProblems"/>), so a
/// certificate without its private key or a key the app cannot decrypt stops the start instead of every later read. No text names a path's content or a password. Outside the server mode, <see cref="StateOf(IServiceProvider)"/>
/// reports the real state including the framework's fallback, for start warnings.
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

    public const string RoundTripPurpose = "CogiArt.Common.Hosting.KeyRingCheck";
    public const string RoundTripProblem =
        "The Data Protection key ring failed the start check (every unexpired key in the repository must be decrypted, the most recently created one when all have expired or been revoked, then a protect/unprotect round trip; for example a key ring certificate without its private key, or a key the app cannot decrypt); nothing the app protects could be read back.";

    private const int RoundTripProbeBytes = 32;
    private const string KeyElement = "key";
    private const string ExpirationDateElement = "expirationDate";
    private const string CreationDateElement = "creationDate";
    private const string EncryptedSecretName = "encryptedSecret";
    private const string DecryptorTypeAttribute = "decryptorType";
    private const string EncryptorProbeElement = "probe";
    private const string KeyFilePattern = "key-*.xml";
    private const string EncryptedSecretElement = "<encryptedSecret";
    private const string DecryptorTypePrefix = "decryptorType=\"";
    private const string Dot = ".";
    private const string AzureWebSitesInstanceVariable = "WEBSITE_INSTANCE_ID";
    private const string HomeVariable = "HOME";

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
    /// The key ring part that needs a usable ring: <see cref="ReadStoredKeys"/> and, only when that found no problem,
    /// <see cref="ProbeProblems"/>. Run it only when <see cref="FindProblems"/> found none, so a key is never written unprotected.
    /// With automatic key generation off (a check that must write nothing) and only retired keys in the ring, the read is the whole
    /// answer: the probe would need a new key, which a start of the app creates.
    /// </summary>
    /// <param name="services">The app's services (Data Protection provider, key management options, decryptor dependencies)</param>
    /// <param name="now">The current time; decides which keys have expired</param>
    public static IReadOnlyList<string> RoundTripProblems(IServiceProvider services, DateTimeOffset now)
    {
        var stored = ReadStoredKeys(services, now);
        if (stored.Problems.Count > 0
            || (stored.OnlyRetiredKeys && !services.GetRequiredService<IOptions<KeyManagementOptions>>().Value.AutoGenerateKeys))
        {
            return stored.Problems;
        }

        return ProbeProblems(services, now);
    }

    /// <summary>For a command that must write nothing: what <see cref="ReadStoredKeys"/> finds, and nothing for an app that keeps no
    /// keys of its own.</summary>
    internal static IReadOnlyList<string> ReadProblems(IServiceProvider services, DateTimeOffset now) =>
        services.GetService<IOptions<KeyManagementOptions>>()?.Value.XmlRepository is null ? [] : ReadStoredKeys(services, now).Problems;

    /// <summary>
    /// Reads the repository without writing to it. A key is retired when it has expired or was revoked. Every other key must be
    /// decryptable by the decryptor it names (a key without a readable expiration date counts as unexpired); when all keys are
    /// retired, the most recently created one must be.
    /// The app's encryptor and its decryptor must also round-trip a value in memory, which covers an empty ring: a certificate
    /// without its private key is found before the first key is written.
    /// </summary>
    /// <param name="services">The app's services (key management options, decryptor dependencies)</param>
    /// <param name="now">The current time; decides which keys have expired</param>
    internal static KcStoredKeyRead ReadStoredKeys(IServiceProvider services, DateTimeOffset now)
    {
        try
        {
            var options = services.GetRequiredService<IOptions<KeyManagementOptions>>().Value;
            RoundTripInMemory(options.XmlEncryptor, services);
            var elements = StoredElements(options.XmlRepository);
            var revocations = new KcKeyRevocations(elements);
            var keys = elements.Where(element => element.Name.LocalName == KeyElement).ToList();
            var retired = keys.Where(key => IsExpired(key, now) || revocations.Covers(key, Created(key))).ToList();
            foreach (var secret in keys.Except(retired).SelectMany(EncryptedSecrets))
            {
                Decrypt(secret, services);
            }

            var unreadable = retired.Where(key => !IsReadable(key, services)).ToList();
            var onlyRetired = keys.Count > 0 && retired.Count == keys.Count;
            return onlyRetired && unreadable.Contains(keys.MaxBy(Created)!)
                ? new KcStoredKeyRead([RoundTripProblem], unreadable.Count, onlyRetired)
                : new KcStoredKeyRead([], unreadable.Count, onlyRetired);
        }
        catch (Exception exception) when (IsKeyRingFailure(exception))
        {
            return new KcStoredKeyRead([RoundTripProblem], 0, OnlyRetiredKeys: false);
        }
    }

    /// <summary>
    /// The write part: protects a random probe with the app's key ring and reads it back (purpose <see cref="RoundTripPurpose"/>;
    /// creates a key when the ring has no usable one), then reads the stored keys afresh: the key manager keeps the keys it created
    /// or read in memory, so only that second read shows a key the next start could not decrypt. Run it only after
    /// <see cref="ReadStoredKeys"/> found no problem (the start also waits for its other checks), so a refused start writes nothing.
    /// </summary>
    /// <param name="services">The app's services (Data Protection provider, key management options, decryptor dependencies)</param>
    /// <param name="now">The current time; decides which keys have expired</param>
    internal static IReadOnlyList<string> ProbeProblems(IServiceProvider services, DateTimeOffset now)
    {
        try
        {
            var protector = services.GetRequiredService<IDataProtectionProvider>().CreateProtector(RoundTripPurpose);
            var probe = Convert.ToBase64String(RandomNumberGenerator.GetBytes(RoundTripProbeBytes));
            return string.Equals(protector.Unprotect(protector.Protect(probe)), probe, StringComparison.Ordinal)
                ? ReadStoredKeys(services, now).Problems
                : [RoundTripProblem];
        }
        catch (Exception exception) when (IsKeyRingFailure(exception))
        {
            return [RoundTripProblem];
        }
    }

    /// <summary>
    /// The real state of the app's key ring: what the app configured, and where it configured nothing, what the framework falls back to
    /// (<see cref="FrameworkFallback"/>). Unlike <see cref="FindProblems"/> (the strict server mode, which accepts only the app's own
    /// repository and encryptor), a framework default that keeps the keys in a file or the registry counts as persisted.
    /// </summary>
    /// <param name="services">The app's services (Data Protection provider and key management options)</param>
    public static KcKeyRingState StateOf(IServiceProvider services)
    {
        var provider = services.GetService<IDataProtectionProvider>();
        return StateOf(
            provider is null ? null : services.GetRequiredService<IOptions<KeyManagementOptions>>().Value,
            provider is EphemeralDataProtectionProvider,
            FrameworkFallback,
            OperatingSystem.IsWindows());
    }

    /// <summary>
    /// The decision rule of <see cref="StateOf(IServiceProvider)"/>: no Data Protection or the ephemeral provider is neither persisted nor
    /// protected; a repository the app set is persisted, protected when an encryptor is set that encrypts (not
    /// <see cref="NullXmlEncryptor"/>); without a repository the framework's
    /// fallback decides (the app's encryptor, if any, replaces the fallback's, as in <c>XmlKeyManager</c>).
    /// </summary>
    /// <param name="keys">The app's key management options after configuration; null when the app registered no Data Protection</param>
    /// <param name="ephemeralProvider">True when the provider is <see cref="EphemeralDataProtectionProvider"/></param>
    /// <param name="fallback">The framework's fallback; called only when the app set no repository</param>
    /// <param name="isWindows">True on Windows, where the profile fallback encrypts with DPAPI</param>
    public static KcKeyRingState StateOf(KeyManagementOptions? keys, bool ephemeralProvider, Func<KcKeyRingFallback> fallback, bool isWindows)
    {
        if (keys is null || ephemeralProvider)
        {
            return new KcKeyRingState(Persisted: false, ProtectedAtRest: false);
        }

        if (keys.XmlRepository is not null)
        {
            return new KcKeyRingState(Persisted: true, ProtectedAtRest: Encrypts(keys.XmlEncryptor));
        }

        var resolved = fallback();
        var encryptedByFallback = resolved == KcKeyRingFallback.HklmRegistry || (resolved == KcKeyRingFallback.UserProfile && isWindows);
        return resolved == KcKeyRingFallback.Ephemeral
            ? new KcKeyRingState(Persisted: false, ProtectedAtRest: false)
            : new KcKeyRingState(Persisted: true, ProtectedAtRest: keys.XmlEncryptor is null ? encryptedByFallback : Encrypts(keys.XmlEncryptor));
    }

    /// <summary>
    /// Resolves the framework's fallback with its own public defaults, in its order (ASP.NET Core 10,
    /// <c>XmlKeyManager.GetFallbackKeyRepositoryEncryptorPair</c>): Azure App Service, then
    /// <see cref="FileSystemXmlRepository.DefaultKeyStorageDirectory"/> (null without a usable user profile; the framework creates the
    /// folder), then <see cref="RegistryXmlRepository.DefaultRegistryKey"/> on Windows, else in memory.
    /// </summary>
    public static KcKeyRingFallback FrameworkFallback()
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(AzureWebSitesInstanceVariable))
            && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(HomeVariable)))
        {
            return KcKeyRingFallback.AzureWebSites;
        }

        if (FileSystemXmlRepository.DefaultKeyStorageDirectory is not null)
        {
            return KcKeyRingFallback.UserProfile;
        }

        return OperatingSystem.IsWindows() && RegistryXmlRepository.DefaultRegistryKey is not null
            ? KcKeyRingFallback.HklmRegistry
            : KcKeyRingFallback.Ephemeral;
    }

    private static bool IsKeyRingFailure(Exception exception) =>
        exception is CryptographicException or InvalidOperationException or IOException or UnauthorizedAccessException
            or FormatException or TypeLoadException or XmlException;

    /// <summary>The repository's elements; a file-system folder that does not exist is empty and stays missing (reading would create it).</summary>
    private static IReadOnlyCollection<XElement> StoredElements(IXmlRepository? repository) =>
        repository is null || (repository is FileSystemXmlRepository files && !Directory.Exists(files.Directory.FullName))
            ? []
            : repository.GetAllElements();

    private static bool IsExpired(XElement key, DateTimeOffset now) =>
        KcKeyRevocations.Date(key, ExpirationDateElement) is { } expires && expires <= now;

    private static DateTimeOffset Created(XElement key) => KcKeyRevocations.Date(key, CreationDateElement) ?? DateTimeOffset.MinValue;

    private static bool IsReadable(XElement key, IServiceProvider services)
    {
        try
        {
            var secrets = EncryptedSecrets(key).ToList();
            foreach (var secret in secrets)
            {
                Decrypt(secret, services);
            }

            return secrets.Count > 0;
        }
        catch (Exception exception) when (IsKeyRingFailure(exception))
        {
            return false;
        }
    }

    private static void RoundTripInMemory(IXmlEncryptor? encryptor, IServiceProvider services)
    {
        if (encryptor is null)
        {
            return;
        }

        var encrypted = encryptor.Encrypt(new XElement(EncryptorProbeElement, Convert.ToBase64String(RandomNumberGenerator.GetBytes(RoundTripProbeBytes))));
        var decryptor = (IXmlDecryptor)ActivatorUtilities.CreateInstance(services, encrypted.DecryptorType);
        decryptor.Decrypt(encrypted.EncryptedElement);
    }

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

    private static bool Encrypts(IXmlEncryptor? encryptor) => encryptor is not null and not NullXmlEncryptor;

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
            .Select(ReadableText)
            .OfType<string>()
            .Any(text => !text.Contains(EncryptedSecretElement, StringComparison.Ordinal)
                || !accepted.Any(decryptor => text.Contains(DecryptorTypePrefix + typeof(EncryptedXmlDecryptor).Namespace + Dot + decryptor, StringComparison.Ordinal)));
    }

    /// <summary>The file's text; null when it cannot be opened, which <see cref="ReadStoredKeys"/> then reports.</summary>
    private static string? ReadableText(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
