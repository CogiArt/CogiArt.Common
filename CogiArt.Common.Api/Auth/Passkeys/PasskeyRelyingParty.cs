// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Auth.Passkeys;

/// <summary>
/// The WebAuthn relying party on fido2-net-lib (ported from the reference app): it writes the options of a challenge and checks the
/// browser's answer against them. The host of <see cref="KcAuthOptions.PasskeyOrigin"/> is the RP id and that exact origin, port
/// included, the only one accepted; an answer given inside a frame of another page is refused. Adding asks for a discoverable
/// credential; both ways demand user verification. No metadata service is used, so nothing is fetched from outside. Options and
/// answers travel as the JSON the browser uses. Every check failure, a malformed answer included, becomes null, logged by its type only.
/// </summary>
/// <param name="options">The origin and the name of the app</param>
/// <param name="logger">Logs the type of a refused answer only</param>
public sealed class PasskeyRelyingParty(IOptions<CogiArtCommonOptions> options, ILogger<PasskeyRelyingParty> logger)
{
    private const string UserHandlePrefix = "owner|";
    private const string CrossOriginMember = "crossOrigin";
    private const string TopOriginMember = "topOrigin";
    private const string NotConfiguredMessage = "Passkeys need Auth.PasskeyOrigin.";
    private const string RefusedMessage = "Passkey answer refused ({ExceptionType})";

    private static readonly IReadOnlyList<PubKeyCredParam> Algorithms = [PubKeyCredParam.ES256, PubKeyCredParam.RS256];

    private readonly Lazy<Fido2> _fido2 = new(() => Create(options.Value.Auth));

    /// <param name="known">The owner's passkeys, so an authenticator that holds one is not offered again</param>
    public string CreateRegistrationOptions(IReadOnlyList<OwnerPasskey> known)
    {
        var auth = options.Value.Auth;
        return _fido2.Value.RequestNewCredential(new RequestNewCredentialParams
        {
            User = new Fido2User { Id = UserHandleOf(auth), Name = auth.TotpIssuer, DisplayName = auth.TotpIssuer },
            ExcludeCredentials = Descriptors(known),
            AuthenticatorSelection = new AuthenticatorSelection
            {
                ResidentKey = ResidentKeyRequirement.Required,
                UserVerification = UserVerificationRequirement.Required,
            },
            AttestationPreference = AttestationConveyancePreference.None,
            PubKeyCredParams = Algorithms,
        }).ToJson();
    }

    /// <param name="allowed">The passkeys that may answer</param>
    public string CreateAssertionOptions(IReadOnlyList<OwnerPasskey> allowed) =>
        _fido2.Value.GetAssertionOptions(new GetAssertionOptionsParams
        {
            AllowedCredentials = Descriptors(allowed),
            UserVerification = UserVerificationRequirement.Required,
        }).ToJson();

    public async Task<VerifiedPasskeyRegistration?> VerifyRegistrationAsync(
        string optionsJson, JsonElement credential, CancellationToken cancellationToken)
    {
        try
        {
            var original = CredentialCreateOptions.FromJson(optionsJson);
            if (credential.Deserialize<AuthenticatorAttestationRawResponse>()
                    is not { RawId: not null, Response: { ClientDataJson: not null, AttestationObject: not null } } answer
                || IsFramed(answer.Response.ClientDataJson))
            {
                return null;
            }

            var made = await _fido2.Value.MakeNewCredentialAsync(
                new MakeNewCredentialParams
                {
                    AttestationResponse = answer,
                    OriginalOptions = original,
                    IsCredentialIdUniqueToUserCallback = (_, _) => Task.FromResult(true),
                },
                cancellationToken);
            return made.Id.Length > PasskeyDefaults.CredentialIdMaxBytes || made.PublicKey.Length > PasskeyDefaults.PublicKeyMaxBytes
                ? null
                : new VerifiedPasskeyRegistration(made.Id, made.PublicKey, original.User.Id, made.SignCount);
        }
        catch (Exception exception) when (IsRefusal(exception))
        {
            logger.LogWarning(RefusedMessage, exception.GetType().Name);
            return null;
        }
    }

    /// <returns>The credential id the answer names, or null when it names none that can be read</returns>
    public byte[]? ReadCredentialId(JsonElement credential)
    {
        try
        {
            return credential.Deserialize<AuthenticatorAssertionRawResponse>()?.RawId
                is { Length: > 0 and <= PasskeyDefaults.CredentialIdMaxBytes } id ? id : null;
        }
        catch (Exception exception) when (IsRefusal(exception))
        {
            logger.LogWarning(RefusedMessage, exception.GetType().Name);
            return null;
        }
    }

    /// <returns>The signature counter the authenticator signed, or null when the answer does not pass</returns>
    public async Task<long?> VerifyAssertionAsync(
        string optionsJson, JsonElement credential, OwnerPasskey passkey, CancellationToken cancellationToken)
    {
        try
        {
            if (credential.Deserialize<AuthenticatorAssertionRawResponse>()
                    is not { RawId: not null, Response: { ClientDataJson: not null, AuthenticatorData: not null, Signature: not null } } answer
                || IsFramed(answer.Response.ClientDataJson))
            {
                return null;
            }

            var result = await _fido2.Value.MakeAssertionAsync(
                new MakeAssertionParams
                {
                    AssertionResponse = answer,
                    OriginalOptions = AssertionOptions.FromJson(optionsJson),
                    StoredPublicKey = passkey.PublicKey,
                    StoredSignatureCounter = (uint)passkey.SignCount,
                    IsUserHandleOwnerOfCredentialIdCallback = (named, _) => Task.FromResult(
                        named.UserHandle.AsSpan().SequenceEqual(passkey.UserHandle)
                        && named.CredentialId.AsSpan().SequenceEqual(passkey.CredentialId)),
                },
                cancellationToken);
            return result.SignCount;
        }
        catch (Exception exception) when (IsRefusal(exception))
        {
            logger.LogWarning(RefusedMessage, exception.GetType().Name);
            return null;
        }
    }

    private static List<PublicKeyCredentialDescriptor> Descriptors(IReadOnlyList<OwnerPasskey> passkeys) =>
        passkeys.Select(passkey => new PublicKeyCredentialDescriptor(passkey.CredentialId)).ToList();

    // An authenticator keeps one passkey per host and user handle, and apps on one computer share the host: the origin tells them apart.
    private static byte[] UserHandleOf(KcAuthOptions auth) => SHA256.HashData(Encoding.UTF8.GetBytes(UserHandlePrefix + auth.PasskeyOrigin));

    private static bool IsFramed(byte[] clientDataJson)
    {
        using var clientData = JsonDocument.Parse(clientDataJson);
        return (clientData.RootElement.TryGetProperty(CrossOriginMember, out var crossOrigin) && crossOrigin.ValueKind != JsonValueKind.False)
            || clientData.RootElement.TryGetProperty(TopOriginMember, out _);
    }

    private static Fido2 Create(KcAuthOptions auth)
    {
        var origin = auth.PasskeyOrigin ?? throw new InvalidOperationException(NotConfiguredMessage);
        return new Fido2(new Fido2Configuration
        {
            RPID = new Uri(origin).Host,
            RPName = auth.TotpIssuer,
            Origins = new HashSet<string>(StringComparer.Ordinal) { origin },
            Timeout = (uint)TimeSpan.FromMinutes(PasskeyDefaults.ChallengeMinutes).TotalMilliseconds,
        });
    }

    private static bool IsRefusal(Exception exception) =>
        exception is Fido2VerificationException or JsonException or FormatException or ArgumentException or InvalidOperationException
            // An algorithm this computer has no native library for; the two that are asked for need none.
            or DllNotFoundException or TypeInitializationException
            or NotSupportedException or CryptographicException or System.Formats.Cbor.CborContentException;
}
