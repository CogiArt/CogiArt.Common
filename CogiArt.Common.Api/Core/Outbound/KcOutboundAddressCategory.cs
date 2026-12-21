// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core.Outbound;

/// <summary>
/// Why the outbound address guard refuses an address that is not on the allow-list (only logged, never sent to a client).
/// </summary>
public enum KcOutboundAddressCategory
{
    Loopback = 0,
    LinkLocal = 1,
    Private = 2,
    Unspecified = 3,
    Multicast = 4,
    Reserved = 5,
}
