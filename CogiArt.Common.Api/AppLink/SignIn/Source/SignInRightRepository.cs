// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Source;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>The section list of a connected app in the app's database context.</summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class SignInRightRepository<TContext>(TContext context) : ISignInRightRepository
    where TContext : DbContext
{
    public Task<string?> FindSectionsAsync(Guid linkId, CancellationToken cancellationToken) =>
        Link(linkId).Select(client => (string?)client.AllowedSections).FirstOrDefaultAsync(cancellationToken);

    public async Task<bool> TryReplaceSectionsAsync(
        Guid linkId, string expected, string sections, CancellationToken cancellationToken) =>
        await Link(linkId).Where(client => client.AllowedSections == expected)
            .ExecuteUpdateAsync(set => set.SetProperty(client => client.AllowedSections, sections), cancellationToken) == 1;

    private IQueryable<AppLinkClient> Link(Guid linkId) =>
        context.Set<AppLinkClient>().AsNoTracking()
            .Where(client => client.Id == linkId && client.State != AppLinkClientState.Revoked);
}
