// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Discovery;

/// <summary>
/// The optional body of the provider discovery.
/// </summary>
/// <param name="WebSearch">True also asks the app's web search; false or no body is the catalogue only</param>
public sealed class DiscoverLlmProvidersInput
{
    public bool WebSearch { get; set; }
}
