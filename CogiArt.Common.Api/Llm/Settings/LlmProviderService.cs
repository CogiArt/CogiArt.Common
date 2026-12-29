// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Core.Text;
using Microsoft.EntityFrameworkCore;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Secrets;

namespace CogiArt.Common.Api.Llm.Settings;

/// <summary>
/// Lists, adds, changes and deletes the stored providers. The key is never returned, only whether one is stored and whether a stored
/// one no longer opens (<see cref="LlmProviderSummary.KeyUnreadable"/>; then the owner enters it again).
/// Adding: the name is cleaned like an untrusted name (<see cref="TextSanitizer.CleanName"/>); the endpoint must pass the endpoint
/// rule (<see cref="LlmEndpointPolicy.NormalizeBaseUrl"/>) and is stored normalised; the key is encrypted before it is stored, and a
/// provider that needs no key stores none (a key sent with it is dropped). A provider stored with a key is switched on, whatever the
/// enabled flag says ("who enters a key, switches it on"). Nothing is stored for a name that is empty after cleaning, a refused
/// endpoint, or an id that exists in any letter case.
/// Changing: a field left out (null) keeps its stored value; a name empty after cleaning changes nothing. Whenever the resulting
/// provider needs no key, the stored key is deleted and no key the request carries is stored. A new endpoint on another scheme, host or
/// port clears the stored key unless a key comes with the same request, so a key never travels to a host it was not entered for; a
/// resulting endpoint the rule refuses changes nothing. A key stored by the change switches the provider on; a save without a new key
/// sets the enabled flag as sent.
/// Deleting removes the provider with its models, unless it holds the default model.
/// Both writes report whether the endpoint changed (<see cref="LlmProviderWriteOutcome{T}"/>); the app's audit is called by the
/// endpoint, never here.
/// In an app linked to a source, a shared provider can neither be changed nor deleted, and no new provider with a key is stored.
/// </summary>
/// <param name="repository">Reads and stores the providers</param>
/// <param name="protector">Encrypts the API key</param>
/// <param name="endpointPolicy">The endpoint rule with the app's switch for a key over plain http</param>
/// <param name="usability">Tells whether a stored key still opens (listed as <c>keyUnreadable</c>)</param>
/// <param name="upstream">Whether this app is linked to a source; null without the linked side</param>
public sealed class LlmProviderService(
    ILlmSettingsRepository repository, ISecretProtector protector, LlmEndpointPolicy endpointPolicy, LlmModelUsability usability,
    ILlmProviderRest rest, IAppLinkUpstreamState? upstream = null)
{
    public async Task<List<LlmProviderSummary>> ListAsync(CancellationToken cancellationToken)
    {
        var providers = await repository.ListProvidersAsync(cancellationToken);
        return providers
            .Select(provider => new LlmProviderSummary(
                provider.ProviderId, provider.ProviderName, provider.BaseUrl, provider.RequiresApiKey,
                !string.IsNullOrEmpty(provider.ProtectedApiKey), provider.IsEnabled, provider.ApiVersion, provider.Priority, usability.IsKeyUnreadable(provider),
                provider.IsShared))
            .ToList();
    }

    public async Task<LlmProviderWriteOutcome<CreateLlmProviderResult>> CreateAsync(
        LlmProviderCreateInput input, CancellationToken cancellationToken)
    {
        var name = TextSanitizer.CleanName(input.ProviderName, LlmProviderRules.NameMaxLength);
        if (name.Length == 0)
        {
            return new(CreateLlmProviderResult.InvalidProviderName, false);
        }

        if (input.RequiresApiKey && upstream is not null && await upstream.IsManagedElsewhereAsync(cancellationToken))
        {
            return new(CreateLlmProviderResult.ManagedElsewhere, false);
        }

        var apiKey = input.RequiresApiKey && !string.IsNullOrWhiteSpace(input.ApiKey) ? input.ApiKey.Trim() : null;
        string? baseUrl = null;
        if (input.BaseUrl is not null)
        {
            baseUrl = endpointPolicy.NormalizeBaseUrl(input.BaseUrl, input.RequiresApiKey, apiKey is not null);
            if (baseUrl is null)
            {
                return new(CreateLlmProviderResult.InvalidBaseUrl, false);
            }
        }

        var provider = new LlmProviderSetting
        {
            Id = Guid.NewGuid(),
            ProviderId = input.ProviderId,
            ProviderName = name,
            ProtectedApiKey = apiKey is null ? null : protector.Protect(apiKey),
            BaseUrl = baseUrl,
            ApiVersion = string.IsNullOrEmpty(input.ApiVersion) ? null : input.ApiVersion,
            RequiresApiKey = input.RequiresApiKey,
            IsEnabled = apiKey is not null || input.IsEnabled,
            Priority = input.Priority,
        };

        if (!await repository.TryAddProviderAsync(provider, cancellationToken))
        {
            return new(CreateLlmProviderResult.DuplicateProviderId, false);
        }

        // The owner typed this address: a note left by an earlier provider of the same id does not hold it back.
        await rest.ForgetAsync([input.ProviderId], cancellationToken);
        return new(CreateLlmProviderResult.Created, baseUrl is not null);
    }

    /// <summary>
    /// Whether a change would send content or a key somewhere else: a new key, or an address other than the stored one. False for an
    /// unknown or shared provider, whose change is refused anyway.
    /// </summary>
    /// <param name="providerId">Id of the stored provider</param>
    /// <param name="input">The change asked for</param>
    /// <returns>True when the update switches a provider of the owner on that is off now (a sent key switches on, too)</returns>
    public async Task<bool> SwitchesOnAsync(string providerId, LlmProviderUpdateInput input, CancellationToken cancellationToken) =>
        (input.IsEnabled == true || !string.IsNullOrWhiteSpace(input.ApiKey)) && await repository.ReadProviderAsync(providerId, cancellationToken) is { IsEnabled: false };

    /// <returns>What the owner sees of a provider besides where it leads: whether it is on and its name; null for none</returns>
    internal async Task<(bool Enabled, string Name)?> ShownStateAsync(string providerId, CancellationToken cancellationToken) =>
        await repository.ReadProviderAsync(providerId, cancellationToken) is { } provider ? (provider.IsEnabled, provider.ProviderName) : null;

    /// <returns>True when the update switches on an own provider outside this machine and network, so that content goes there anew</returns>
    public async Task<bool> SwitchesOnInternetAsync(string providerId, LlmProviderUpdateInput input, CancellationToken cancellationToken) =>
        await SwitchesOnAsync(providerId, input, cancellationToken)
        && await repository.ReadProviderAsync(providerId, cancellationToken) is { IsShared: false } provider
        && !AppLinkLocalModelRule.IsLocal(provider.BaseUrl);

    /// <returns>True when the update takes the stored key of an own provider away</returns>
    internal async Task<bool> DropsKeyAsync(string providerId, LlmProviderUpdateInput input, CancellationToken cancellationToken) =>
        await repository.ReadProviderAsync(providerId, cancellationToken) is { IsShared: false, ProtectedApiKey.Length: > 0 } provider
        && (input.ClearApiKey || !(input.RequiresApiKey ?? provider.RequiresApiKey));

    /// <returns>True unless the update only renames, reorders or switches off; a new key or address is told by <see cref="ChangesDestinationAsync"/> too</returns>
    internal async Task<bool> ChangesMoreThanNameOrderAndOffAsync(string providerId, LlmProviderUpdateInput input, CancellationToken cancellationToken) =>
        await SwitchesOnAsync(providerId, input, cancellationToken)
        || await DropsKeyAsync(providerId, input, cancellationToken)
        || await ChangesDestinationAsync(providerId, input, cancellationToken)
        || (await repository.ReadProviderAsync(providerId, cancellationToken) is { IsShared: false } provider
            && ((input.RequiresApiKey ?? provider.RequiresApiKey) != provider.RequiresApiKey
                || (input.ApiVersion ?? provider.ApiVersion ?? string.Empty) != (provider.ApiVersion ?? string.Empty)));

    public async Task<bool> ChangesDestinationAsync(string providerId, LlmProviderUpdateInput input, CancellationToken cancellationToken)
    {
        if (await repository.ReadProviderAsync(providerId, cancellationToken) is not { IsShared: false } provider)
        {
            return false;
        }

        if (!input.ClearApiKey && !string.IsNullOrWhiteSpace(input.ApiKey))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(input.BaseUrl))
        {
            return false;
        }

        var sent = endpointPolicy.NormalizeBaseUrl(input.BaseUrl, false, false) ?? input.BaseUrl.Trim();
        return !string.Equals(sent, provider.BaseUrl, StringComparison.Ordinal);
    }

    public async Task<LlmProviderWriteOutcome<UpdateLlmProviderResult>> UpdateAsync(
        string providerId, LlmProviderUpdateInput input, CancellationToken cancellationToken)
    {
        var provider = await repository.FindProviderAsync(providerId, cancellationToken);
        if (provider is null)
        {
            return new(UpdateLlmProviderResult.UnknownProvider, false);
        }

        if (provider.IsShared)
        {
            return new(UpdateLlmProviderResult.ManagedElsewhere, false);
        }

        var name = input.ProviderName is null ? provider.ProviderName : TextSanitizer.CleanName(input.ProviderName, LlmProviderRules.NameMaxLength);
        if (name.Length == 0)
        {
            return new(UpdateLlmProviderResult.InvalidProviderName, false);
        }

        var baseUrlSent = !string.IsNullOrWhiteSpace(input.BaseUrl);
        var resultingRequiresApiKey = input.RequiresApiKey ?? provider.RequiresApiKey;
        var keyDropped = input.ClearApiKey || !resultingRequiresApiKey;
        var endpointChanged = baseUrlSent && !LlmProviderEndpointRule.IsSameEndpoint(provider.BaseUrl, input.BaseUrl!.Trim());
        var newKeySent = !keyDropped && !string.IsNullOrWhiteSpace(input.ApiKey);
        var storedKeyStays = !keyDropped && !endpointChanged && !string.IsNullOrEmpty(provider.ProtectedApiKey);
        var resultingHasApiKey = newKeySent || storedKeyStays;
        var resultingBaseUrl = baseUrlSent
            ? endpointPolicy.NormalizeBaseUrl(input.BaseUrl, resultingRequiresApiKey, resultingHasApiKey)
            : provider.BaseUrl;
        if (resultingBaseUrl is null || !endpointPolicy.IsAllowed(resultingBaseUrl, resultingRequiresApiKey, resultingHasApiKey))
        {
            return new(UpdateLlmProviderResult.InvalidBaseUrl, false);
        }

        provider.ProviderName = name;
        provider.RequiresApiKey = resultingRequiresApiKey;
        provider.ApiVersion = input.ApiVersion switch
        {
            null => provider.ApiVersion,
            { Length: 0 } => null,
            _ => input.ApiVersion,
        };
        provider.Priority = input.Priority ?? provider.Priority;

        if (newKeySent)
        {
            provider.ProtectedApiKey = protector.Protect(input.ApiKey!.Trim());
        }
        else if (!storedKeyStays)
        {
            provider.ProtectedApiKey = null;
        }

        if (baseUrlSent)
        {
            provider.BaseUrl = resultingBaseUrl;
        }

        provider.IsEnabled = newKeySent || input.IsEnabled;
        try
        {
            await repository.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(UpdateLlmProviderResult.Conflict, false);
        }

        if (endpointChanged)
        {
            await rest.ForgetAsync([provider.ProviderId], cancellationToken);
        }

        return new(UpdateLlmProviderResult.Updated, endpointChanged);
    }

    /// <summary>
    /// Deletes a provider with its models; the provider of the default model is refused. A running call keeps the provider it resolved
    /// at its start and is not affected.
    /// </summary>
    /// <param name="providerId">Id of the stored provider</param>
    public async Task<DeleteLlmProviderResult> DeleteAsync(string providerId, CancellationToken cancellationToken)
    {
        if ((await repository.ReadProviderAsync(providerId, cancellationToken))?.IsShared == true)
        {
            return DeleteLlmProviderResult.ManagedElsewhere;
        }

        var result = await repository.RemoveProviderAsync(providerId, cancellationToken);
        if (result == DeleteLlmProviderResult.Deleted)
        {
            await rest.ForgetAsync([providerId], cancellationToken);
        }

        return result;
    }
}
