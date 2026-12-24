// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>What a copy does or did, for the preview and the AI page. It never holds a key.</summary>
public sealed class AppLinkNotes
{
    public const int KeptAddressChanges = 20;

    public List<AppLinkEntry> Providers { get; init; } = [];

    /// <summary>Model ids that already belong to another provider here, or do not fit.</summary>
    public List<string> SkippedModels { get; init; } = [];

    public List<string> SwitchedOffModels { get; init; } = [];

    /// <summary>Names of the providers that only work on the source's machine.</summary>
    public List<string> OnlyAtSource { get; init; } = [];

    /// <summary>
    /// Names of the earlier copies that stay in use with their keys, because the source has shared no active provider over this
    /// connection yet. Empty from the first one on.
    /// </summary>
    public List<string> KeptUntilShared { get; init; } = [];

    public List<AppLinkAddressChange> AddressChanges { get; init; } = [];

    /// <summary>The source's default model when it cannot be used here, so the app keeps its own.</summary>
    public string? DefaultNotUsable { get; set; }

    /// <summary>The source's default model while it applies here.</summary>
    public string? DefaultNow { get; set; }

    /// <summary>True when the source's default model that applies or is asked about does not run on this machine or network.</summary>
    public bool DefaultInCloud { get; set; }

    /// <summary>Set while the app keeps its local default and the owner has not said whether the source's replaces it.</summary>
    public AppLinkDefaultQuestion? DefaultQuestion { get; set; }

    /// <summary>
    /// The name of the own local default model, kept while it is the default, also after its provider was replaced and it was
    /// switched off, so that a cloud model never takes its place without the owner's answer.
    /// </summary>
    public string? OwnDefault { get; set; }

    /// <summary>The offered model the owner declined; it is not asked about again.</summary>
    public string? DefaultDeclined { get; set; }

    /// <summary>
    /// True once the source shared an active provider over this connection. The notes belong to one connection, every connect empties
    /// them. What the source shares has an entry, and once it shared something each copy it does not share is entered as
    /// <see cref="AppLinkEntryKind.Removed"/>, so this stays true after it deleted everything.
    /// </summary>
    public bool SourceHasShared() => Providers.Any(entry => entry.Kind != AppLinkEntryKind.OnlyHere);
}
