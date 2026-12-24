// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>
/// The request the linked app's server makes and its page passes on, as
/// <c>cogiart-signin1.&lt;link id&gt;.&lt;attempt id&gt;.&lt;verifier hash&gt;.&lt;kind&gt;</c>. It is not a secret, carries no proof
/// and fits into a URL fragment. Every part has a fixed form, and only the exact text <see cref="Format"/> writes is read.
/// </summary>
public sealed class SignInRequest
{
    private const char Separator = '.';
    private const int PartCount = 5;
    private const int PrefixPart = 0;
    private const int LinkPart = 1;
    private const int AttemptPart = 2;
    private const int HashPart = 3;
    private const int KindPart = 4;
    private const string IdFormat = "N";

    private SignInRequest(Guid linkId, Guid attemptId, string verifierHash, SignInKind kind)
    {
        LinkId = linkId;
        AttemptId = attemptId;
        VerifierHash = verifierHash;
        Kind = kind;
    }

    public Guid LinkId { get; }

    public Guid AttemptId { get; }

    public string VerifierHash { get; }

    public SignInKind Kind { get; }

    public static SignInRequest Create(Guid linkId, Guid attemptId, SignInVerifier verifier, SignInKind kind)
    {
        if (linkId == Guid.Empty || attemptId == Guid.Empty)
        {
            throw new ArgumentException("The link id and the attempt id must be set.");
        }

        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        return new SignInRequest(linkId, attemptId, verifier.Hash(), kind);
    }

    /// <returns>The request; null when the text is not exactly one request</returns>
    public static SignInRequest? Parse(string? text)
    {
        var parts = text is { Length: <= SignInLimits.MaxRequestLength } ? text.Split(Separator) : [];
        if (parts.Length != PartCount
            || parts[PrefixPart] != SignInProtocol.RequestPrefix
            || !Guid.TryParseExact(parts[LinkPart], IdFormat, out var linkId) || linkId == Guid.Empty
            || !Guid.TryParseExact(parts[AttemptPart], IdFormat, out var attemptId) || attemptId == Guid.Empty
            || !IsHash(parts[HashPart])
            || SignInKinds.Parse(parts[KindPart]) is not { } kind)
        {
            return null;
        }

        var request = new SignInRequest(linkId, attemptId, parts[HashPart], kind);
        return string.Equals(request.Format(), text, StringComparison.Ordinal) ? request : null;
    }

    public string Format() =>
        string.Join(
            Separator, SignInProtocol.RequestPrefix, LinkId.ToString(IdFormat, CultureInfo.InvariantCulture),
            AttemptId.ToString(IdFormat, CultureInfo.InvariantCulture), VerifierHash, SignInKinds.Text(Kind));

    internal static bool IsHash(string text) =>
        text.Length == SignInRandomValue.HashLength && text.All(char.IsAsciiHexDigitLower);
}
