// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>One provider in the preview or in the notes of the last copy.</summary>
public sealed record AppLinkEntry(string ProviderId, string ProviderName, AppLinkEntryKind Kind, string? BaseUrl);
