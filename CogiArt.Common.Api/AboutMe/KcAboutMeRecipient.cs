// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>A linked app that gets kinds of facts.</summary>
/// <param name="name">The name the owner's page shows</param>
/// <param name="kinds">What it gets</param>
public sealed class KcAboutMeRecipient(string name, params AboutMeKind[] kinds)
{
    public string Name { get; } = name;

    public IReadOnlyList<AboutMeKind> Kinds { get; } = kinds;

    /// <summary>Other names a link of this app may carry.</summary>
    public IReadOnlyList<string> AlsoKnownAs { get; init; } = [];

    internal bool Is(string linkName) =>
        AlsoKnownAs.Prepend(Name).Any(name => string.Equals(name, linkName, StringComparison.OrdinalIgnoreCase));
}
