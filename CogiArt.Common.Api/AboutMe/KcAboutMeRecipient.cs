// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>An app that gets kinds of facts.</summary>
/// <param name="appKind">The value the source notes on a connection made for this app</param>
/// <param name="name">The name the owner's page shows</param>
/// <param name="kinds">What it gets</param>
public sealed class KcAboutMeRecipient(string appKind, string name, params AboutMeKind[] kinds)
{
    public string AppKind { get; } = appKind;

    public string Name { get; } = name;

    public IReadOnlyList<AboutMeKind> Kinds { get; } = kinds;

    /// <summary>The app names a pairing command of this app may be given; the name shown when empty.</summary>
    public IReadOnlyList<string> PairingNames { get; init; } = [];

    internal bool IsPairedAs(string commandName) =>
        (PairingNames.Count > 0 ? PairingNames : [Name]).Any(name => string.Equals(name, commandName, StringComparison.OrdinalIgnoreCase));
}
