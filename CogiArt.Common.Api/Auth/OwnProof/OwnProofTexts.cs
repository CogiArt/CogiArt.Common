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

    public const int MaxHeaderLength = 1024;
}
