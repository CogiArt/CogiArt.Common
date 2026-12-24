// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core.Notices;

/// <summary>What the owner is told about. An app may store the number: never renumber.</summary>
public enum OwnerSecurityNoticeKind
{
    /// <summary>At the source: another app connected. The name is the one the app gave; it is not proven.</summary>
    AppConnected = 0,

    /// <summary>At the linked app: root connected it with a source. The name is the one of the source.</summary>
    ConnectedToHouse = 1,

    /// <summary>At the linked app: the source moved an AI service to another address. The name is the one of the service.</summary>
    AiAddressChanged = 2,
}
