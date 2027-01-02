// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Providers;

/// <summary>
/// The provider of a resolved model and its model id. <paramref name="LocalCandidateBaseUrl"/> is the stored base URL when the
/// provider is the generic OpenAI-compatible client, which really talks to that address, and null for every named cloud client,
/// which never counts as local whatever its stored URL says. An app uses it to decide whether a call stays in the house.
/// </summary>
/// <param name="Provider">The configured provider client</param>
/// <param name="ApiModelId">The provider-side model id</param>
/// <param name="LocalCandidateBaseUrl">The base URL a local rule may judge, or null</param>
/// <param name="IsMasked">True when the provider replaces personal values before a text leaves; it then offers no stream and takes no image</param>
public sealed record ConfiguredLlm(ILLMProvider Provider, string ApiModelId, string? LocalCandidateBaseUrl = null, string? ProviderName = null,
    string? ProviderAddress = null, bool IsMasked = false);