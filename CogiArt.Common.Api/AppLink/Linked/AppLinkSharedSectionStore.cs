// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Sections;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>Keeps the shared sections in the app's database and hands their content to the services they lie over.</summary>
/// <param name="context">The app's database context</param>
public sealed class AppLinkSharedSectionStore<TContext>(TContext context) : IAppLinkSharedSectionStore, IAppLinkSharedContent
    where TContext : DbContext
{
    public async Task<IReadOnlyList<AppLinkSharedSection>> ListAsync(CancellationToken cancellationToken) =>
        await context.Set<AppLinkSharedSection>()
            .Select(row => new AppLinkSharedSection { Section = row.Section, State = row.State, Tag = row.Tag })
            .ToListAsync(cancellationToken);

    public async Task<byte[]?> ReadAsync(string section, CancellationToken cancellationToken) =>
        await context.Set<AppLinkSharedSection>().AsNoTracking()
            .Where(row => row.Section == section && row.State == AppLinkSharedSectionState.Held
                && context.Set<AppLinkSource>().Any(source => source.State == AppLinkLinkState.Active))
            .Select(row => row.Content)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task SaveAsync(AppLinkSharedSection section, CancellationToken cancellationToken)
    {
        await RemoveAsync(section.Section, cancellationToken);
        var entry = context.Set<AppLinkSharedSection>().Add(section);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            entry.State = EntityState.Detached;
        }
    }

    public Task RemoveAsync(string section, CancellationToken cancellationToken) =>
        context.Set<AppLinkSharedSection>().Where(row => row.Section == section).ExecuteDeleteAsync(cancellationToken);

    public Task ClearAsync(CancellationToken cancellationToken) =>
        context.Set<AppLinkSharedSection>().Where(row => row.Section != AppLinkLocalSections.SpeechCloudConsent)
            .ExecuteDeleteAsync(cancellationToken);

    public async Task<byte[]?> ReadLocalAsync(string section, CancellationToken cancellationToken) =>
        await context.Set<AppLinkSharedSection>().AsNoTracking()
            .Where(row => row.Section == section && row.State == AppLinkSharedSectionState.Held)
            .Select(row => row.Content)
            .FirstOrDefaultAsync(cancellationToken);
}
