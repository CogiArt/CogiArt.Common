// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Buffers.Text;
using System.Formats.Cbor;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// A software authenticator for the tests: one ES256 key pair and a credential id, answering registration and assertion options the way
/// a browser would (attestation <c>none</c>, user present and verified, a signature counter that grows by one per assertion unless a
/// test sets it). The origin and the host of an answer are parameters, so a wrong origin or a wrong RP-ID is one argument away.
/// </summary>
internal sealed class SoftwarePasskey : IDisposable
{
    private const byte UserPresent = 0x01;
    private const byte UserVerified = 0x04;
    private const byte AttestedCredentialData = 0x40;
    private const int CoseKeyType = 1;
    private const int CoseAlgorithm = 3;
    private const int CoseCurve = -1;
    private const int CoseX = -2;
    private const int CoseY = -3;
    private const int CoseKeyTypeEc2 = 2;
    private const int CoseAlgorithmEs256 = -7;
    private const int CoseCurveP256 = 1;
    private const int AaGuidBytes = 16;

    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    public byte[] CredentialId { get; init; } = RandomNumberGenerator.GetBytes(SHA256.HashSizeInBytes);

    public uint SignCount { get; set; }

    /// <summary>False for an authenticator that reports the user present but not verified (no fingerprint, face or PIN).</summary>
    public bool VerifiesUser { get; set; } = true;

    /// <summary>What the browser says about a surrounding page; false for the app's own page.</summary>
    public bool CrossOrigin { get; set; }

    public string? UserHandle { get; set; }

    /// <summary>What a registration sends as the public key; the real one when null.</summary>
    public byte[]? PublicKey { get; init; }

    /// <param name="optionsJson">The registration options the server sent</param>
    /// <param name="origin">The origin the browser reports</param>
    /// <param name="rpId">The host the authenticator signs for</param>
    /// <param name="format">The attestation format the answer names</param>
    /// <param name="statement">Writes the attestation statement; an empty map without it</param>
    public JsonObject Register(string optionsJson, string origin, string rpId, string format = "none", Action<CborWriter>? statement = null)
    {
        UserHandle = JsonDocument.Parse(optionsJson).RootElement.GetProperty("user").GetProperty("id").GetString();
        var clientData = ClientData("webauthn.create", ChallengeOf(optionsJson), origin);
        var authData = AuthenticatorData(rpId, Flags() | AttestedCredentialData, attested: true);
        var writer = new CborWriter(CborConformanceMode.Lax);
        writer.WriteStartMap(3);
        writer.WriteTextString("fmt");
        writer.WriteTextString(format);
        writer.WriteTextString("attStmt");
        if (statement is null)
        {
            writer.WriteStartMap(0);
            writer.WriteEndMap();
        }
        else
        {
            statement(writer);
        }

        writer.WriteTextString("authData");
        writer.WriteByteString(authData);
        writer.WriteEndMap();
        return new JsonObject
        {
            ["id"] = Base64Url.EncodeToString(CredentialId),
            ["rawId"] = Base64Url.EncodeToString(CredentialId),
            ["type"] = "public-key",
            ["response"] = new JsonObject
            {
                ["attestationObject"] = Base64Url.EncodeToString(writer.Encode()),
                ["clientDataJSON"] = Base64Url.EncodeToString(clientData),
            },
            ["clientExtensionResults"] = new JsonObject(),
        };
    }

    /// <param name="optionsJson">The assertion options the server sent</param>
    /// <param name="origin">The origin the browser reports</param>
    /// <param name="rpId">The host the authenticator signs for</param>
    /// <param name="nextSignCount">True to count one up before signing (a counting authenticator)</param>
    public JsonObject Assert(string optionsJson, string origin, string rpId, bool nextSignCount = true)
    {
        if (nextSignCount)
        {
            SignCount++;
        }

        var clientData = ClientData("webauthn.get", ChallengeOf(optionsJson), origin);
        var authData = AuthenticatorData(rpId, Flags(), attested: false);
        var signature = _key.SignData([.. authData, .. SHA256.HashData(clientData)], HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        return new JsonObject
        {
            ["id"] = Base64Url.EncodeToString(CredentialId),
            ["rawId"] = Base64Url.EncodeToString(CredentialId),
            ["type"] = "public-key",
            ["response"] = new JsonObject
            {
                ["authenticatorData"] = Base64Url.EncodeToString(authData),
                ["clientDataJSON"] = Base64Url.EncodeToString(clientData),
                ["signature"] = Base64Url.EncodeToString(signature),
                ["userHandle"] = UserHandle,
            },
            ["clientExtensionResults"] = new JsonObject(),
        };
    }

    public void Dispose() => _key.Dispose();

    private int Flags() => VerifiesUser ? UserPresent | UserVerified : UserPresent;

    private static string ChallengeOf(string optionsJson) =>
        JsonDocument.Parse(optionsJson).RootElement.GetProperty("challenge").GetString()!;

    private byte[] ClientData(string type, string challenge, string origin) =>
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { type, challenge, origin, crossOrigin = CrossOrigin }));

    private byte[] AuthenticatorData(string rpId, int flags, bool attested)
    {
        var data = new List<byte>(SHA256.HashData(Encoding.UTF8.GetBytes(rpId))) { (byte)flags };
        var counter = new byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32BigEndian(counter, SignCount);
        data.AddRange(counter);
        if (attested)
        {
            data.AddRange(new byte[AaGuidBytes]);
            var length = new byte[sizeof(ushort)];
            BinaryPrimitives.WriteUInt16BigEndian(length, (ushort)CredentialId.Length);
            data.AddRange(length);
            data.AddRange(CredentialId);
            data.AddRange(PublicKey ?? CoseKey());
        }

        return [.. data];
    }

    /// <summary>A public key of the algorithm that needs the native library (EdDSA with Ed25519).</summary>
    public static byte[] Ed25519Key()
    {
        const int octetKeyPair = 1;
        const int edDsa = -8;
        const int ed25519 = 6;
        var writer = new CborWriter(CborConformanceMode.Lax);
        writer.WriteStartMap(4);
        writer.WriteInt32(CoseKeyType);
        writer.WriteInt32(octetKeyPair);
        writer.WriteInt32(CoseAlgorithm);
        writer.WriteInt32(edDsa);
        writer.WriteInt32(CoseCurve);
        writer.WriteInt32(ed25519);
        writer.WriteInt32(CoseX);
        writer.WriteByteString(SHA256.HashData([]));
        writer.WriteEndMap();
        return writer.Encode();
    }

    private byte[] CoseKey()
    {
        var parameters = _key.ExportParameters(false);
        var writer = new CborWriter(CborConformanceMode.Lax);
        writer.WriteStartMap(5);
        writer.WriteInt32(CoseKeyType);
        writer.WriteInt32(CoseKeyTypeEc2);
        writer.WriteInt32(CoseAlgorithm);
        writer.WriteInt32(CoseAlgorithmEs256);
        writer.WriteInt32(CoseCurve);
        writer.WriteInt32(CoseCurveP256);
        writer.WriteInt32(CoseX);
        writer.WriteByteString(parameters.Q.X!);
        writer.WriteInt32(CoseY);
        writer.WriteByteString(parameters.Q.Y!);
        writer.WriteEndMap();
        return writer.Encode();
    }
}
