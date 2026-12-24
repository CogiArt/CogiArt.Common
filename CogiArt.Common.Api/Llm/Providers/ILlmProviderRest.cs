// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;

namespace CogiArt.Common.Api.Llm.Providers;

/// <summary>Whether a stored provider is held back until the owner confirms its address.</summary>
public interface ILlmProviderRest
{
    Task<bool> IsRestingAsync(LlmProviderSetting provider, CancellationToken cancellationToken);
}
