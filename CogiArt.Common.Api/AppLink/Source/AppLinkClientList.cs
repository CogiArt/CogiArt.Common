// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>The connected apps, why no new code can be created, if so, and the sections of shared settings this app offers.</summary>
public sealed record AppLinkClientList(bool Locked, bool Linked, IReadOnlyList<AppLinkClientSummary> Clients, IReadOnlyList<string> OfferedSharedSections);
