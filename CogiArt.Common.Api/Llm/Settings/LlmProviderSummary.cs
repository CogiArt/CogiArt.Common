// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Settings;

/// <summary>
/// A stored provider as the owner sees it; the key itself is never part of it, only whether one is stored and, as
/// <see cref="KeyUnreadable"/>, whether a stored key no longer opens (other key ring or purpose): the provider then cannot answer
/// until the key is entered again. <see cref="IsShared"/> marks a provider managed at a linked source: it is read-only here.
/// </summary>
public sealed record LlmProviderSummary(
    string ProviderId,
    string ProviderName,
    string? BaseUrl,
    bool RequiresApiKey,
    bool HasApiKey,
    bool IsEnabled,
    string? ApiVersion,
    int Priority,
    bool KeyUnreadable,
    bool IsShared = false);
