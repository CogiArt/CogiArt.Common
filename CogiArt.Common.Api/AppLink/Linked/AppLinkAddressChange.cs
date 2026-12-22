// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>An address the source changed for a provider this app already used.</summary>
public sealed record AppLinkAddressChange(string ProviderName, string OldAddress, string NewAddress, DateTime ChangedUtc);
