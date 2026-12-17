// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Llm;

/// <summary>
/// What the operator of the installation decided about the AI settings.
/// </summary>
/// <param name="ProviderSettingsLocked">True when the AI provider settings of this installation are locked</param>
public sealed record LlmAdministrationSummary(bool ProviderSettingsLocked);
