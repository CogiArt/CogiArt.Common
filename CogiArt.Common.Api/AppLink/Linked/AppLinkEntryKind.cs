// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>What a copy does to one provider.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<AppLinkEntryKind>))]
public enum AppLinkEntryKind
{
    /// <summary>Managed at the source from now on; no own key is replaced.</summary>
    Shared,

    /// <summary>Managed at the source and replaces the key stored here.</summary>
    Replaces,

    /// <summary>Only stored here; stays as it is.</summary>
    OnlyHere,

    /// <summary>The source's address is not accepted here; the provider is not taken over.</summary>
    AddressRefused,

    /// <summary>No longer shared by the source; switched off here and its key cleared.</summary>
    Removed,

    /// <summary>The source's entry does not fit this app's limits; nothing is changed for it.</summary>
    NotAccepted,

    /// <summary>The source shares a provider this app uses as its own; it stays until the owner confirms the preview.</summary>
    AwaitsConfirmation,
}
