// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AboutMe;

/// <summary>Keeps the marks in the app's database.</summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class AboutMeAppMarks<TContext>(TContext context) : IAboutMeAppMarks
    where TContext : DbContext
{
    public async Task AddAsync(Guid linkId, string appKind, CancellationToken cancellationToken) =>
        await context.Database.ExecuteSqlAsync(
            $"INSERT INTO owner_about_me_app (link_id, app_kind) VALUES ({linkId}, {appKind}) ON CONFLICT (link_id) DO NOTHING",
            cancellationToken);

    public async Task<string?> ReadAsync(Guid linkId, CancellationToken cancellationToken) =>
        await context.Set<AboutMeAppMark>().AsNoTracking().Where(mark => mark.LinkId == linkId).Select(mark => mark.AppKind)
            .FirstOrDefaultAsync(cancellationToken);
}
