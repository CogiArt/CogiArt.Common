// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth;

/// <summary>
/// Marks a route that needs a fresh owner sign-in (set by <see cref="KcFreshSignIn.RequireFreshOwnerSignIn{TBuilder}"/>), so a guard can
/// see the rule on the endpoint (an endpoint filter alone is invisible to it).
/// </summary>
public sealed class KcFreshSignInMetadata
{
    public static readonly KcFreshSignInMetadata Instance = new();

    private KcFreshSignInMetadata()
    {
    }
}
