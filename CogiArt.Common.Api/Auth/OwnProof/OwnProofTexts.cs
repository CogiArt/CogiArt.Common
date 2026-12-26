// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.OwnProof;

/// <summary>The wire words of the own proof; the UI matches them.</summary>
public static class OwnProofTexts
{
    /// <summary>The scheme of the <c>Authorization</c> header that carries a proof.</summary>
    public const string Scheme = "KcProof";

    /// <summary>The value of <see cref="KcFreshSignIn.HeaderName"/> on every answer about a missing or refused proof.</summary>
    public const string HeaderValue = "proof";

    public const string AuthenticatorRequiredTitle = "authenticatorRequired";

    /// <summary>Title of the 422 for a code that was right and has been used already; only after the right password.</summary>
    public const string CodeUsedTitle = "codeUsed";

    /// <summary>Title of the 422 for a passkey that does not count for this request; it does not say why.</summary>
    public const string PasskeyRefusedTitle = "passkeyRefused";

    /// <summary>Title of the 403 for a passkey on a route that takes password and code only.</summary>
    public const string PasswordAndCodeRequiredTitle = "passwordAndCodeRequired";

    /// <summary>On the 403 without a proof, with <see cref="PasskeyOffered"/>: the owner has a passkey and this route takes it.</summary>
    public const string PasskeyHeaderName = "X-Kc-Passkey";

    public const string PasskeyOffered = "offered";

    /// <summary>Room for the longest answer of a passkey; a proxy passes on header lines of 8 KB.</summary>
    public const int MaxHeaderLength = 6144;
}
