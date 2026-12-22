// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// How the owner's sensitive link routes demand a fresh sign-in; both map methods need one, so a route is never mapped without it.
/// </summary>
public sealed class KcAppLinkFreshSignIn
{
    private KcAppLinkFreshSignIn(string? policyName) => PolicyName = policyName;

    /// <summary>The library's Auth area: the owner scheme must be its scheme.</summary>
    public static KcAppLinkFreshSignIn LibraryAuth { get; } = new((string?)null);

    /// <summary>The app's authorization policy; null with <see cref="LibraryAuth"/>.</summary>
    public string? PolicyName { get; }

    /// <param name="policyName">A registered authorization policy that demands a fresh sign-in</param>
    public static KcAppLinkFreshSignIn Policy(string policyName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policyName);
        return new KcAppLinkFreshSignIn(policyName);
    }
}
