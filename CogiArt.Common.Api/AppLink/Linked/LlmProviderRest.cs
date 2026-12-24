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
    public Task RecordAsync(
        IReadOnlyDictionary<string, string?> before, IEnumerable<LlmProviderSetting> after, CancellationToken cancellationToken) =>
        ChangeAsync(entries =>
        {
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

            return changed;
        }, cancellationToken);

    /// <summary>Ends the rest of providers the owner just saw and applied.</summary>
    public Task ForgetAsync(IEnumerable<string> providerIds, CancellationToken cancellationToken) =>
        ChangeAsync(entries => providerIds.Count(entries.Remove) > 0, cancellationToken);

    /// <returns>False when that provider does not rest at the address that was shown</returns>
    public async Task<bool> ConfirmAsync(
        string providerId, string shown, IEnumerable<LlmProviderSetting> providers, CancellationToken cancellationToken)
    {
        var confirmed = false;
        await ChangeAsync(entries => confirmed = providers.Any(provider =>
                string.Equals(provider.ProviderId, providerId, StringComparison.OrdinalIgnoreCase)
                && Rests(entries, provider)
                && string.Equals(OriginOf(provider.BaseUrl), shown, StringComparison.Ordinal))
            && entries.Remove(providerId), cancellationToken);
        return confirmed;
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

    private async Task<Dictionary<string, LlmRestingOrigin>> ReadAsync(CancellationToken cancellationToken) =>
        Parse(await store.ReadLocalAsync(AppLinkLocalSections.LlmHostRest, cancellationToken));

    // Read and written under one lock, so two changes at once cannot undo each other.
    private Task ChangeAsync(Func<Dictionary<string, LlmRestingOrigin>, bool> change, CancellationToken cancellationToken) =>
        store.ChangeLocalAsync(AppLinkLocalSections.LlmHostRest, content =>
        {
            var entries = Parse(content);
            return change(entries) ? JsonSerializer.SerializeToUtf8Bytes(entries.Values) : null;
        }, cancellationToken);

    private static Dictionary<string, LlmRestingOrigin> Parse(byte[]? content) =>
        (content is null ? [] : JsonSerializer.Deserialize<List<LlmRestingOrigin>>(content)!)
            .ToDictionary(entry => entry.ProviderId, StringComparer.OrdinalIgnoreCase);
}
