// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>The places of the switcher; never the app that asks.</summary>
/// <param name="Apps">The entries; empty when there is nothing to switch to</param>
/// <param name="Frame">The frame around the apps, from the app's own settings; left out where there is none</param>
public sealed record SignInAppList(
    IReadOnlyList<SignInAppEntry> Apps,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Frame = null)
{
    public static readonly SignInAppList Empty = new([]);
}
