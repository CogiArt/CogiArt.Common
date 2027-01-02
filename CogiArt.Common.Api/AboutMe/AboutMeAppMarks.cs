// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Source;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AboutMe;

/// <summary>Keeps the marks in the app's database.</summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class AboutMeAppMarks<TContext>(TContext context) : IAboutMeAppMarks
    where TContext : DbContext
{
    public async Task AddAsync(Guid linkId, string appKind, CancellationToken cancellationToken)
    {
        // Codes that were replaced or lapsed leave no row behind.
        await context.Database.ExecuteSqlRawAsync(
            "DELETE FROM owner_about_me_app WHERE link_id NOT IN (SELECT id FROM app_link_client)", cancellationToken);
        await context.Database.ExecuteSqlAsync(
            $"INSERT INTO owner_about_me_app (link_id, app_kind) VALUES ({linkId}, {appKind}) ON CONFLICT (link_id) DO NOTHING",
            cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> ReadAllAsync(CancellationToken cancellationToken) =>
        await context.Set<AboutMeAppMark>().AsNoTracking().ToDictionaryAsync(mark => mark.LinkId, mark => mark.AppKind, cancellationToken);

    public async Task<IReadOnlyList<string>> ReadActiveKindsAsync(CancellationToken cancellationToken) =>
        await context.Set<AboutMeAppMark>().AsNoTracking()
            .Where(mark => context.Set<AppLinkClient>().Any(client => client.Id == mark.LinkId && client.State == AppLinkClientState.Active))
            .Select(mark => mark.AppKind).Distinct().ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<string>> ReadMaskingKindsAsync(CancellationToken cancellationToken)
    {
        var links = await context.Set<AboutMeAppMark>().AsNoTracking()
            .Join(context.Set<AppLinkClient>().Where(client => client.State == AppLinkClientState.Active),
                mark => mark.LinkId, client => client.Id, (mark, client) => new { mark.AppKind, client.AllowedSections })
            .ToListAsync(cancellationToken);
        return links.Where(link => AppLinkSections.Allows(link.AllowedSections, AboutMeMaskSection.Name)).Select(link => link.AppKind).Distinct().ToList();
    }

    public async Task RemoveAsync(Guid linkId, CancellationToken cancellationToken) =>
        await context.Set<AboutMeAppMark>().Where(mark => mark.LinkId == linkId).ExecuteDeleteAsync(cancellationToken);

    public async Task RemoveAllAsync(CancellationToken cancellationToken) =>
        await context.Set<AboutMeAppMark>().ExecuteDeleteAsync(cancellationToken);

    public async Task<string?> ReadAsync(Guid linkId, CancellationToken cancellationToken) =>
        await context.Set<AboutMeAppMark>().AsNoTracking().Where(mark => mark.LinkId == linkId).Select(mark => mark.AppKind)
            .FirstOrDefaultAsync(cancellationToken);
}
