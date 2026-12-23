// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Sections;

namespace CogiArt.Common.Api.Speech.Shared.Consent;

/// <summary>
/// The cloud services the owner agreed to, kept beside the shared sections of the link: they go away with the link, so a new
/// connection asks again. An app that is not linked has no store and no shared settings.
/// </summary>
/// <param name="content">Reads what is kept</param>
/// <param name="store">Writes it; null in an app that is not linked</param>
public sealed class SpeechCloudConsents(IAppLinkSharedContent content, IAppLinkSharedSectionStore? store = null)
{
    private const string Section = AppLinkLocalSections.SpeechCloudConsent;

    /// <summary>False where the app has no store for them: no background sync changes an address there, and nothing is asked.</summary>
    public bool CanKeep => store is not null;

    public async Task<IReadOnlySet<string>> ReadAsync(CancellationToken cancellationToken)
    {
        var kept = store is null
            ? await content.ReadAsync(Section, cancellationToken)
            : await store.ReadLocalAsync(Section, cancellationToken);
        return kept is null ? new HashSet<string>() : JsonSerializer.Deserialize<HashSet<string>>(kept)!;
    }

    public async Task AddAsync(string consent, CancellationToken cancellationToken) =>
        await SaveAsync([.. await ReadAsync(cancellationToken), consent], cancellationToken);

    /// <returns>False when nothing like it was agreed to</returns>
    public async Task<bool> RemoveAsync(string consent, CancellationToken cancellationToken)
    {
        var consents = new HashSet<string>(await ReadAsync(cancellationToken), StringComparer.Ordinal);
        if (!consents.Remove(consent))
        {
            return false;
        }

        await SaveAsync(consents, cancellationToken);
        return true;
    }

    private async Task SaveAsync(HashSet<string> consents, CancellationToken cancellationToken)
    {
        if (store is null)
        {
            return;
        }

        await store.SaveAsync(
            new AppLinkSharedSection
            {
                Section = Section,
                State = AppLinkSharedSectionState.Held,
                Content = JsonSerializer.SerializeToUtf8Bytes(consents),
            },
            cancellationToken);
    }
}
