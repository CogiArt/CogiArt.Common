// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Llm.Settings;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Llm.Providers;

/// <summary>
/// The one decision whether a stored model can answer: its provider exists, model and provider are usable by the stored settings
/// (<see cref="LlmEndpointPolicy"/>) and the provider's stored key, if any, still opens. The resolver, the task list and the task choice
/// all ask here, so the list never shows a model as effective that the resolver would pass over. A key that does not open is logged
/// with the provider id and the exception type only, once per provider and stored value for the life of the process (<see cref="UnreadableKeyLog"/>).
/// </summary>
/// <param name="endpointPolicy">Decides whether a stored model and provider are usable by their settings</param>
/// <param name="protector">Decrypts the stored API key</param>
/// <param name="reported">Remembers which unreadable keys were already logged</param>
/// <param name="logger">Receives the error when a stored key cannot be decrypted</param>
public sealed class LlmModelUsability(
    LlmEndpointPolicy endpointPolicy, ISecretProtector protector, UnreadableKeyLog reported, ILogger<LlmModelUsability> logger)
{
    /// <summary>
    /// True when the model can answer; <paramref name="apiKey"/> is then the decrypted key, or null for a provider that stores none.
    /// </summary>
    /// <param name="model">The stored model</param>
    /// <param name="provider">The model's stored provider, or null when it is gone</param>
    /// <param name="apiKey">The decrypted key when the model is usable</param>
    public bool TryOpen(LlmModelSetting model, LlmProviderSetting? provider, out string? apiKey)
    {
        apiKey = null;
        return provider is not null && endpointPolicy.IsUsable(model, provider) && TryOpenKey(provider, out apiKey);
    }

    /// <summary>
    /// The same decision as <see cref="TryOpen"/> with its reason: a model its settings would allow whose provider's stored key does not
    /// open is <see cref="LlmModelVerdict.KeyUnreadable"/>.
    /// </summary>
    /// <param name="model">The stored model</param>
    /// <param name="provider">The model's stored provider, or null when it is gone</param>
    public LlmModelVerdict Judge(LlmModelSetting model, LlmProviderSetting? provider)
    {
        if (provider is null || !endpointPolicy.IsUsable(model, provider))
        {
            return LlmModelVerdict.NotUsable;
        }

        return TryOpenKey(provider, out _) ? LlmModelVerdict.Usable : LlmModelVerdict.KeyUnreadable;
    }

    /// <summary>True when the provider stores a key that no longer opens; the key and its ciphertext are never returned or logged.</summary>
    /// <param name="provider">The stored provider</param>
    public bool IsKeyUnreadable(LlmProviderSetting provider) => !TryOpenKey(provider, out _);

    /// <summary>
    /// Decrypts the provider's stored key. True with a null key when none is stored; false when the stored key no longer opens.
    /// </summary>
    /// <param name="provider">The stored provider</param>
    /// <param name="apiKey">The decrypted key, or null</param>
    public bool TryOpenKey(LlmProviderSetting provider, out string? apiKey)
    {
        apiKey = null;
        if (string.IsNullOrEmpty(provider.ProtectedApiKey))
        {
            return true;
        }

        try
        {
            apiKey = protector.Unprotect(provider.ProtectedApiKey);
            return true;
        }
        catch (CryptographicException exception)
        {
            if (!reported.ShouldReport(provider.ProviderId, provider.ProtectedApiKey))
            {
                return false;
            }

            logger.LogError(
                "The stored API key of provider {ProviderId} cannot be decrypted ({ExceptionType}); enter the key again",
                provider.ProviderId, exception.GetType().Name);
            return false;
        }
    }
}
