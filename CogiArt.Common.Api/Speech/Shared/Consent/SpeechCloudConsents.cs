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

    public async Task<IReadOnlySet<string>> ReadAsync(CancellationToken cancellationToken) =>
        Parse(store is null
            ? await content.ReadAsync(Section, cancellationToken)
            : await store.ReadLocalAsync(Section, cancellationToken));

    public Task AddAsync(string consent, CancellationToken cancellationToken) =>
        ChangeAsync(consents => consents.Add(consent), cancellationToken);

    /// <returns>False when nothing like it was agreed to</returns>
    public async Task<bool> RemoveAsync(string consent, CancellationToken cancellationToken)
    {
        if (store is null)
        {
            return (await ReadAsync(cancellationToken)).Contains(consent);
        }

        var removed = false;
        await ChangeAsync(consents => removed = consents.Remove(consent), cancellationToken);
        return removed;
    }

    private static HashSet<string> Parse(byte[]? kept) =>
        kept is null ? new HashSet<string>(StringComparer.Ordinal) : new(JsonSerializer.Deserialize<List<string>>(kept)!, StringComparer.Ordinal);

    // Read and written under one lock: a withdrawal must not come back through a change made at the same time.
    private Task ChangeAsync(Func<HashSet<string>, bool> change, CancellationToken cancellationToken) =>
        store is null
            ? Task.CompletedTask
            : store.ChangeLocalAsync(Section, kept =>
            {
                var consents = Parse(kept);
                return change(consents) ? JsonSerializer.SerializeToUtf8Bytes(consents) : null;
            }, cancellationToken);
}
