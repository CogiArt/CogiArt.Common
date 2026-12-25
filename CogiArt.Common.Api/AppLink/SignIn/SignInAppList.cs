// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>The places of the switcher; never the app that asks.</summary>
/// <param name="Apps">The entries; empty when there is nothing to switch to</param>
public sealed record SignInAppList(IReadOnlyList<SignInAppEntry> Apps)
{
    public static readonly SignInAppList Empty = new([]);
}
