// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>The source's check of a collection: a yes is handed out only with both the verifier and the release value.</summary>
public static class SignInCollectionCheck
{
    /// <param name="verifier">The verifier sent, null when unreadable</param>
    /// <param name="releaseValue">The release value sent, null when unreadable</param>
    /// <param name="storedVerifierHash">The hash the request carried</param>
    /// <param name="storedReleaseValueHash">The hash stored with the yes</param>
    public static bool Matches(
        SignInVerifier? verifier, SignInReleaseValue? releaseValue, string? storedVerifierHash, string? storedReleaseValueHash)
    {
        var verifierMatches = verifier?.Matches(storedVerifierHash) ?? false;
        var releaseMatches = releaseValue?.Matches(storedReleaseValueHash) ?? false;
        return verifierMatches & releaseMatches;
    }
}
