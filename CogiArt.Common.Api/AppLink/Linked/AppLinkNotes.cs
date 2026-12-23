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

    public List<AppLinkAddressChange> AddressChanges { get; init; } = [];

    /// <summary>The source's default model when it cannot be used here, so the app keeps its own.</summary>
    public string? DefaultNotUsable { get; set; }
}
