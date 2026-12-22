// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>The app's providers and models a copy is applied to.</summary>
public sealed record AppLinkLocalSettings(List<LlmProviderSetting> Providers, List<LlmModelSetting> Models);
