// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;

namespace CogiArt.Common.Api.Llm.Sync;

/// <summary>
/// Talks to one stored provider for the model update, with its own key (decrypted inside the implementation) and only at its endpoint.
/// </summary>
public interface ILlmModelEndpointClient
{
    /// <summary>
    /// Reads the provider's model list ("models" below its endpoint).
    /// </summary>
    /// <param name="provider">The stored provider</param>
    Task<ModelList> ListModelsAsync(LlmProviderSetting provider, CancellationToken cancellationToken);

    /// <summary>
    /// Makes one test call of a model: the fixed prompt "Reply with ok", at most 5 output tokens, at most 15 seconds. Nothing else
    /// is sent, never any message of the owner.
    /// </summary>
    /// <param name="provider">The stored provider</param>
    /// <param name="apiModelId">The provider's id of the model</param>
    Task<ModelTestOutcome> TestModelAsync(LlmProviderSetting provider, string apiModelId, CancellationToken cancellationToken);
}
