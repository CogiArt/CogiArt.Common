// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.Llm.Discovery;

/// <summary>
/// The answer of the provider discovery.
/// </summary>
/// <param name="WebSearch">What became of the web search; NotAvailable when none was asked for or the app offers none</param>
/// <param name="Candidates">Catalogue candidates first, then web candidates</param>
/// <param name="WebSearchTokensCharged">Tokens the web search charged; left out of the JSON when none was reported</param>
public sealed record LlmProviderDiscovery(
    WebSearchAvailability WebSearch,
    List<LlmProviderCandidate> Candidates,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? WebSearchTokensCharged = null);
