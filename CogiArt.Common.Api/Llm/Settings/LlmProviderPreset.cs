// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Settings;

/// <summary>
/// One provider the first start stores, disabled and without key.
/// </summary>
/// <param name="ProviderId">Id of the provider</param>
/// <param name="ProviderName">Display name</param>
/// <param name="BaseUrl">Endpoint, with a trailing slash</param>
/// <param name="ApiVersion">API version the provider client needs</param>
/// <param name="RequiresApiKey">Whether the provider needs a key</param>
public sealed record LlmProviderPreset(string ProviderId, string ProviderName, string BaseUrl, string ApiVersion, bool RequiresApiKey);