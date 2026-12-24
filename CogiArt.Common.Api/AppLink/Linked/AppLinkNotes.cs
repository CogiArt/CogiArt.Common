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
    /// Names of the earlier copies that stay in use with their keys, because none of the source's was taken over over this
    /// connection yet. Empty from the first one on; kept with the notice when such a source ends the connection.
    /// </summary>
    public List<string> KeptUntilShared { get; init; } = [];

    public List<AppLinkAddressChange> AddressChanges { get; init; } = [];

    /// <summary>The source's default model when it cannot be used here, so the app keeps its own.</summary>
    public string? DefaultNotUsable { get; set; }

    /// <summary>The source's default model while it applies here.</summary>
    public string? DefaultNow { get; set; }

    /// <summary>True when the source's default model that applies or is asked about does not run on this machine or network.</summary>
    public bool DefaultInCloud { get; set; }

    /// <summary>Set while the app keeps its own default and the owner has not said whether the source's replaces it.</summary>
    public AppLinkDefaultQuestion? DefaultQuestion { get; set; }

    /// <summary>
    /// The name of the own default model (local, or at an own provider), kept while it is the default, also after its provider was replaced and it was
    /// switched off, so that a cloud model never takes its place without the owner's answer.
    /// </summary>
    public string? OwnDefault { get; set; }

    /// <summary>The offered model the owner declined; it is not asked about again.</summary>
    public string? DefaultDeclined { get; set; }

    /// <summary>
    /// True once a provider of the source was taken over here over this connection; one that is refused or waits for the owner is not.
    /// The notes belong to one connection, every connect empties them. Null in notes from before this was noted.
    /// </summary>
    public bool? TookOverProvider { get; set; }

    /// <summary>The answer also for older notes: until then every copy the source did not offer was switched off.</summary>
    public bool SourceHasShared() => TookOverProvider ?? Providers.Any(entry => entry.Kind != AppLinkEntryKind.OnlyHere);
}
