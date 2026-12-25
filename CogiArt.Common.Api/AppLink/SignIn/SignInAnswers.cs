// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Wire;

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>
/// Seals the answers at the source and opens them at the linked app, with the primitives of <see cref="AppLinkCrypto"/>: the key is
/// HKDF-SHA256 of the link key with the fresh request number as salt and the label of the purpose, the associated data is version,
/// link id, kind, attempt id, session reference and request number. Source and reader hold the content to the same rules.
/// </summary>
public static class SignInAnswers
{
    private const string IdFormat = "D";

    /// <param name="purpose">Which of the three answers</param>
    /// <param name="linkKey">The link key</param>
    /// <param name="context">The question being answered</param>
    /// <param name="result">Alive, ended or revoked</param>
    /// <exception cref="ArgumentException">
    /// The other side would not read this answer; in particular alive with less than one whole second left, which the source
    /// answers as ended.
    /// </exception>
    public static AppLinkSealedResponse Seal(
        SignInAnswerPurpose purpose, byte[] linkKey, SignInAnswerContext context, SignInResult result)
    {
        var content = new SignInAnswerContent
        {
            State = State(result.Kind),
            SessionReference = result.SessionReference,
            RemainingSeconds = Seconds(result.Remaining),
            SecondsSinceSignOutEverywhere = Seconds(result.SinceSignOutEverywhere),
            Restricted = result.Restricted ? true : null,
            CredentialVersion = result.CredentialVersion,
        };
        if (ToResult(purpose, context, content) is null)
        {
            throw new ArgumentException("This answer does not fit the question.", nameof(result));
        }

        var sealedAnswer = AppLinkCrypto.Seal(
            Key(purpose, linkKey, context), JsonSerializer.SerializeToUtf8Bytes(content, SignInAnswerContent.Json),
            AssociatedData(context));
        return new AppLinkSealedResponse
        {
            Version = SignInProtocol.Version,
            Nonce = Base64Url.EncodeToString(sealedAnswer.Nonce),
            Cipher = Base64Url.EncodeToString(sealedAnswer.Cipher),
            Tag = Base64Url.EncodeToString(sealedAnswer.Tag),
        };
    }

    /// <param name="purpose">The answer asked for</param>
    /// <param name="linkKey">The link key</param>
    /// <param name="context">The question this app asked</param>
    /// <param name="body">The body of a 200 answer</param>
    /// <returns>Alive, ended or revoked only from a seal that opens; otherwise unreadable</returns>
    public static SignInResult Read(SignInAnswerPurpose purpose, byte[] linkKey, SignInAnswerContext context, byte[] body)
    {
        var key = Key(purpose, linkKey, context);
        if (body.Length > SignInLimits.MaxAnswerBytes)
        {
            return SignInResult.Unreadable;
        }

        try
        {
            var response = JsonSerializer.Deserialize<AppLinkSealedResponse>(body, AppLinkJson.Options);
            if (response is null || response.Version != SignInProtocol.Version)
            {
                return SignInResult.Unreadable;
            }

            var sealedAnswer = new AppLinkSealed(
                Base64Url.DecodeFromChars(response.Nonce), Base64Url.DecodeFromChars(response.Cipher),
                Base64Url.DecodeFromChars(response.Tag));
            var plain = AppLinkCrypto.Open(key, sealedAnswer, AssociatedData(context));
            var content = plain is null ? null : JsonSerializer.Deserialize<SignInAnswerContent>(plain, SignInAnswerContent.Json);
            return (content is null ? null : ToResult(purpose, context, content)) ?? SignInResult.Unreadable;
        }
        catch (Exception exception) when (exception is JsonException or FormatException or ArgumentException)
        {
            return SignInResult.Unreadable;
        }
    }

    private static SignInResult? ToResult(SignInAnswerPurpose purpose, SignInAnswerContext context, SignInAnswerContent content)
    {
        var remaining = content.RemainingSeconds;
        var since = content.SecondsSinceSignOutEverywhere;
        var reference = content.SessionReference;
        // Only a yes that opens a session can be a restricted one.
        if (since < 0 || (content.CredentialVersion is not null && purpose != SignInAnswerPurpose.Status)
            || (content.Restricted is not null && (purpose != SignInAnswerPurpose.Approval || content.State != SignInAnswerStates.Alive)))
        {
            return null;
        }

        var alive = content.State == SignInAnswerStates.Alive;
        var fits = purpose switch
        {
            SignInAnswerPurpose.Approval => context.SessionReference is null && context.AttemptId != Guid.Empty && since is null
                && (alive
                    ? SignInSessionReference.IsValid(reference) && remaining > 0
                    : reference is null && remaining is null),
            SignInAnswerPurpose.Status => reference is null
                && (alive && context.SessionReference is not null ? remaining > 0 : remaining is null),
            SignInAnswerPurpose.SignOff => context.SessionReference is not null && !alive
                && reference is null && remaining is null && since is null,
            _ => false,
        };
        if (!fits)
        {
            return null;
        }

        var sinceTime = Time(since);
        var result = content.State switch
        {
            SignInAnswerStates.Alive => SignInResult.Alive(reference, Time(remaining), sinceTime, content.Restricted == true),
            SignInAnswerStates.Ended => SignInResult.Ended(sinceTime),
            SignInAnswerStates.Revoked => SignInResult.Revoked(sinceTime),
            _ => null,
        };
        return result?.WithCredentialVersion(content.CredentialVersion);
    }

    private static string State(SignInResultKind kind) =>
        kind switch
        {
            SignInResultKind.Alive => SignInAnswerStates.Alive,
            SignInResultKind.Ended => SignInAnswerStates.Ended,
            SignInResultKind.Revoked => SignInAnswerStates.Revoked,
            _ => throw new ArgumentException("The source only says alive, ended or revoked.", nameof(kind)),
        };

    private static byte[] Key(SignInAnswerPurpose purpose, byte[] linkKey, SignInAnswerContext context)
    {
        if (linkKey.Length != AppLinkProtocol.KeyBytes)
        {
            throw new ArgumentException("Not a link key.", nameof(linkKey));
        }

        var label = purpose switch
        {
            SignInAnswerPurpose.Approval => SignInProtocol.ApprovalLabel,
            SignInAnswerPurpose.Status => SignInProtocol.StatusLabel,
            SignInAnswerPurpose.SignOff => SignInProtocol.SignOffLabel,
            _ => throw new ArgumentOutOfRangeException(nameof(purpose)),
        };
        return HKDF.DeriveKey(
            HashAlgorithmName.SHA256, linkKey, AppLinkProtocol.KeyBytes, context.RequestNumber, AppLinkFields.Text(label));
    }

    private static byte[] AssociatedData(SignInAnswerContext context) =>
        AppLinkFields.Join(
            AppLinkFields.Text(SignInProtocol.Version.ToString(CultureInfo.InvariantCulture)),
            AppLinkFields.Text(context.LinkId.ToString(IdFormat, CultureInfo.InvariantCulture)),
            AppLinkFields.Text(SignInKinds.Text(context.Kind)),
            AppLinkFields.Text(context.AttemptId.ToString(IdFormat, CultureInfo.InvariantCulture)),
            AppLinkFields.Text(context.SessionReference ?? string.Empty),
            context.RequestNumber);

    private static int? Seconds(TimeSpan? time) => time is { } value ? checked((int)Math.Floor(value.TotalSeconds)) : null;

    private static TimeSpan? Time(int? seconds) => seconds is { } value ? TimeSpan.FromSeconds(value) : null;
}
