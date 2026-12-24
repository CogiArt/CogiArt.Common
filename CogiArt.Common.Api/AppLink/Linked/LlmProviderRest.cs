// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Core.Endpoints;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Settings;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// The providers that rest: a check of the source that runs by itself moved their address to another scheme, host or port outside this
/// machine, or added them. Kept in a local section, so it outlasts a disconnect. An address of this machine never rests.
/// </summary>
/// <param name="store">Keeps the local section</param>
public sealed class LlmProviderRest(IAppLinkSharedSectionStore store) : ILlmProviderRest
{
    public const string MakerOrigin = "default";

    public async Task<bool> IsRestingAsync(LlmProviderSetting provider, CancellationToken cancellationToken) =>
        Rests(await ReadAsync(cancellationToken), provider);

    /// <param name="providers">The stored providers</param>
    public async Task<IReadOnlyList<AppLinkRestingProvider>> ListAsync(
        IEnumerable<LlmProviderSetting> providers, CancellationToken cancellationToken)
    {
        var entries = await ReadAsync(cancellationToken);
        return [.. providers.Where(provider => Rests(entries, provider))
            .Select(provider => new AppLinkRestingProvider(provider.ProviderId, provider.ProviderName, OriginOf(provider.BaseUrl)))];
    }

    /// <summary>Notes what a check that ran by itself changed.</summary>
    /// <param name="before">The addresses by provider id before the check</param>
    /// <param name="after">The shared providers as the check leaves them</param>
    public async Task RecordAsync(
        IReadOnlyDictionary<string, string?> before, IEnumerable<LlmProviderSetting> after, CancellationToken cancellationToken)
    {
        var entries = await ReadAsync(cancellationToken);
        var changed = false;
        foreach (var provider in after)
        {
            var known = before.TryGetValue(provider.ProviderId, out var address);
            var now = OriginOf(provider.BaseUrl);
            var was = known ? OriginOf(address) : string.Empty;
            if (known && string.Equals(was, now, StringComparison.Ordinal))
            {
                continue;
            }

            var confirmed = entries.TryGetValue(provider.ProviderId, out var entry) ? entry.Confirmed : was;
            changed = true;
            if (IsThisMachine(provider.BaseUrl) || string.Equals(confirmed, now, StringComparison.Ordinal))
            {
                entries.Remove(provider.ProviderId);
            }
            else
            {
                entries[provider.ProviderId] = new LlmRestingOrigin(provider.ProviderId, confirmed);
            }
        }

        if (changed)
        {
            await SaveAsync(entries, cancellationToken);
        }
    }

    /// <summary>Ends the rest of providers the owner just saw and applied.</summary>
    public async Task ForgetAsync(IEnumerable<string> providerIds, CancellationToken cancellationToken)
    {
        var entries = await ReadAsync(cancellationToken);
        if (providerIds.Count(entries.Remove) > 0)
        {
            await SaveAsync(entries, cancellationToken);
        }
    }

    /// <returns>False when that provider does not rest at the address that was shown</returns>
    public async Task<bool> ConfirmAsync(
        string providerId, string shown, IEnumerable<LlmProviderSetting> providers, CancellationToken cancellationToken)
    {
        var resting = await ListAsync(providers, cancellationToken);
        if (!resting.Any(entry => string.Equals(entry.ProviderId, providerId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(entry.Host, shown, StringComparison.Ordinal)))
        {
            return false;
        }

        await ForgetAsync([providerId], cancellationToken);
        return true;
    }

    private static bool Rests(Dictionary<string, LlmRestingOrigin> entries, LlmProviderSetting provider) =>
        entries.TryGetValue(provider.ProviderId, out var entry)
        && !IsThisMachine(provider.BaseUrl)
        && !string.Equals(entry.Confirmed, OriginOf(provider.BaseUrl), StringComparison.Ordinal);

    private static bool IsThisMachine(string? address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) && LocalMachineHostRule.IsThisMachine(uri.DnsSafeHost);

    // No address is the service of the provider's maker, which is an origin of its own.
    private static string OriginOf(string? address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri)
            ? uri.Scheme + Uri.SchemeDelimiter + KcDisplayHost.Of(uri)
            : MakerOrigin;

    private async Task<Dictionary<string, LlmRestingOrigin>> ReadAsync(CancellationToken cancellationToken)
    {
        var content = await store.ReadLocalAsync(AppLinkLocalSections.LlmHostRest, cancellationToken);
        return (content is null ? [] : JsonSerializer.Deserialize<List<LlmRestingOrigin>>(content)!)
            .ToDictionary(entry => entry.ProviderId, StringComparer.OrdinalIgnoreCase);
    }

    private Task SaveAsync(Dictionary<string, LlmRestingOrigin> entries, CancellationToken cancellationToken) =>
        store.SaveAsync(
            new AppLinkSharedSection
            {
                Section = AppLinkLocalSections.LlmHostRest,
                State = AppLinkSharedSectionState.Held,
                Content = JsonSerializer.SerializeToUtf8Bytes(entries.Values),
            },
            cancellationToken);
}
