// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>What the emergency links have in common, whoever keeps the sessions.</summary>
/// <param name="context">The app's database context of the current scope</param>
public abstract class EmergencyLinkRows<TContext>(TContext context)
    where TContext : DbContext
{
    protected TContext Context { get; } = context;

    protected DbSet<EmergencyLink> Links => Context.Set<EmergencyLink>();

    public Task<bool> IsReadyAsync(CancellationToken cancellationToken) =>
        AppConnectionSchema.HasAsync(Links.Select(link => link.Id), cancellationToken);

    public Task<List<EmergencyLink>> ListUnseenAsync(CancellationToken cancellationToken) =>
        Links.AsNoTracking().Where(link => link.UsedUtc != null && link.SeenUtc == null).OrderBy(link => link.UsedUtc)
            .ToListAsync(cancellationToken);

    public async Task<bool> MarkSeenAsync(Guid id, DateTime seenUtc) =>
        await Links.Where(link => link.Id == id && link.UsedUtc != null && link.SeenUtc == null)
            .ExecuteUpdateAsync(set => set.SetProperty(link => link.SeenUtc, seenUtc), CancellationToken.None) == 1;

    public Task TidyAsync(DateTime nowUtc)
    {
        var old = nowUtc - EmergencyLinkRules.Retention;
        var veryOld = nowUtc - EmergencyLinkRules.UnreportedRetention;
        return Links
            .Where(link => link.UsedUtc == null
                ? link.ExpiresUtc < old
                : link.SeenUtc < veryOld || (link.SeenUtc < old && link.ReportedUtc < old))
            .ExecuteDeleteAsync(CancellationToken.None);
    }

    protected IQueryable<EmergencyLink> OpenLinks(string valueHash, DateTime nowUtc) =>
        Links.Where(link => link.ValueHash == valueHash && link.UsedUtc == null && link.InvalidatedUtc == null
            && link.CreatedUtc <= nowUtc && link.ExpiresUtc > nowUtc);

    protected async Task SaveAsync(params object[] rows)
    {
        Context.AddRange(rows);
        try
        {
            await Context.SaveChangesAsync(CancellationToken.None);
        }
        finally
        {
            foreach (var row in rows)
            {
                Context.Entry(row).State = EntityState.Detached;
            }
        }
    }
}
