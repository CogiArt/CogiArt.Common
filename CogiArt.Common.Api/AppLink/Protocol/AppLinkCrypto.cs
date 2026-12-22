// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;

namespace CogiArt.Common.Api.AppLink.Protocol;

/// <summary>
/// The cryptography of the link protocol, built from .NET's own primitives only. The link code's secret is never sent: the source
/// finds it by its SHA-256 and the linked app proves it with an HMAC. The link key is HKDF-SHA256 over the ECDH secret with the code
/// secret as salt and both public keys as info. Public keys travel as SubjectPublicKeyInfo and only P-256 points are accepted
/// (a point off the curve is refused by the platform; Windows reports it as <see cref="PlatformNotSupportedException"/>).
/// </summary>
public static class AppLinkCrypto
{
    private const int PublicPointBytes = 64;

    private static readonly byte[] P256PublicKeyHeader =
        Convert.FromHexString("3059301306072A8648CE3D020106082A8648CE3D030107034200" + "04");

    /// <returns>A fresh ephemeral key pair; the caller disposes it</returns>
    public static ECDiffieHellman CreateKeyPair() => ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);

    public static byte[] ExportPublicKey(ECDiffieHellman keyPair) => keyPair.ExportSubjectPublicKeyInfo();

    /// <returns>The lower-case hex SHA-256 of the code secret, the value the source looks the code up by</returns>
    public static string CodeHash(byte[] secret) => Convert.ToHexStringLower(SHA256.HashData(secret));

    /// <summary>The proof that the sender knows the code secret, bound to everything it sends.</summary>
    public static byte[] ExchangeProof(byte[] secret, string codeHash, string appName, byte[] clientPublicKey) =>
        HMACSHA256.HashData(
            Expand(secret, AppLinkProtocol.ExchangeProofLabel),
            AppLinkFields.Join(VersionField(), AppLinkFields.Text(codeHash), AppLinkFields.Text(appName), clientPublicKey));

    public static bool VerifyExchangeProof(byte[] secret, string codeHash, string appName, byte[] clientPublicKey, byte[] proof) =>
        CryptographicOperations.FixedTimeEquals(ExchangeProof(secret, codeHash, appName, clientPublicKey), proof);

    /// <summary>The link key both sides compute.</summary>
    /// <param name="own">The own key pair</param>
    /// <param name="otherPublicKey">The other side's public key</param>
    /// <param name="secret">The code secret</param>
    /// <param name="clientPublicKey">The linked app's public key</param>
    /// <param name="sourcePublicKey">The source's public key</param>
    /// <returns>The link key; null when the other public key is not a point of P-256</returns>
    public static byte[]? DeriveLinkKey(
        ECDiffieHellman own, byte[] otherPublicKey, byte[] secret, byte[] clientPublicKey, byte[] sourcePublicKey)
    {
        using var other = ImportPublicKey(otherPublicKey);
        if (other is null)
        {
            return null;
        }

        var pseudoRandomKey = own.DeriveKeyFromHmac(other.PublicKey, HashAlgorithmName.SHA256, secret);
        try
        {
            return HKDF.Expand(
                HashAlgorithmName.SHA256, pseudoRandomKey, AppLinkProtocol.KeyBytes,
                AppLinkFields.Join(AppLinkFields.Text(AppLinkProtocol.LinkKeyLabel), clientPublicKey, sourcePublicKey));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pseudoRandomKey);
        }
    }

    public static byte[] ExchangeAnswerKey(byte[] linkKey) => Expand(linkKey, AppLinkProtocol.ExchangeAnswerLabel);

    public static byte[] ExchangeAnswerData(string codeHash, byte[] clientPublicKey, byte[] sourcePublicKey) =>
        AppLinkFields.Join(VersionField(), AppLinkFields.Text(codeHash), clientPublicKey, sourcePublicKey);

    /// <summary>The key of one section answer; the fresh request number makes an older answer useless for a new request.</summary>
    public static byte[] SectionKey(byte[] linkKey, byte[] requestNumber) =>
        HKDF.DeriveKey(
            HashAlgorithmName.SHA256, linkKey, AppLinkProtocol.KeyBytes, requestNumber,
            AppLinkFields.Text(AppLinkProtocol.SectionLabel));

    public static byte[] SectionData(Guid linkId, string section, byte[] requestNumber) =>
        AppLinkFields.Join(
            VersionField(), AppLinkFields.Text(linkId.ToString("D", CultureInfo.InvariantCulture)), AppLinkFields.Text(section),
            requestNumber);

    /// <summary>A tag that changes when the content changes and tells nobody without the link key anything about it.</summary>
    public static byte[] ContentTag(byte[] linkKey, byte[] content) =>
        HMACSHA256.HashData(Expand(linkKey, AppLinkProtocol.ContentTagLabel), content);

    public static AppLinkSealed Seal(byte[] key, byte[] plainText, byte[] associatedData)
    {
        var nonce = RandomNumberGenerator.GetBytes(AppLinkProtocol.NonceBytes);
        var cipher = new byte[plainText.Length];
        var tag = new byte[AppLinkProtocol.TagBytes];
        using var aes = new AesGcm(key, AppLinkProtocol.TagBytes);
        aes.Encrypt(nonce, plainText, cipher, tag, associatedData);
        return new AppLinkSealed(nonce, cipher, tag);
    }

    /// <returns>The plain text; null when the message does not open with this key and data, or is malformed</returns>
    public static byte[]? Open(byte[] key, AppLinkSealed message, byte[] associatedData)
    {
        if (message.Nonce.Length != AppLinkProtocol.NonceBytes || message.Tag.Length != AppLinkProtocol.TagBytes)
        {
            return null;
        }

        var plainText = new byte[message.Cipher.Length];
        using var aes = new AesGcm(key, AppLinkProtocol.TagBytes);
        try
        {
            aes.Decrypt(message.Nonce, message.Cipher, message.Tag, plainText, associatedData);
            return plainText;
        }
        catch (AuthenticationTagMismatchException)
        {
            return null;
        }
    }

    private static ECDiffieHellman? ImportPublicKey(byte[] publicKey)
    {
        if (publicKey.Length != P256PublicKeyHeader.Length + PublicPointBytes
            || !publicKey.AsSpan().StartsWith(P256PublicKeyHeader))
        {
            return null;
        }

        var key = ECDiffieHellman.Create();
        try
        {
            key.ImportSubjectPublicKeyInfo(publicKey, out _);
            return key;
        }
        catch (Exception exception) when (exception is CryptographicException or PlatformNotSupportedException)
        {
            key.Dispose();
            return null;
        }
    }

    private static byte[] Expand(byte[] keyMaterial, string label) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, keyMaterial, AppLinkProtocol.KeyBytes, salt: null, AppLinkFields.Text(label));

    private static byte[] VersionField() => AppLinkFields.Text(AppLinkProtocol.Version.ToString(CultureInfo.InvariantCulture));
}
