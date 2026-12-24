// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>The yeses in the app's database context.</summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class SignInApprovalRepository<TContext>(TContext context) : ISignInApprovalRepository
    where TContext : DbContext
{
    public async Task<bool> TryAddAsync(SignInApproval approval)
    {
        context.Set<SignInApproval>().Add(approval);
        try
        {
            await context.SaveChangesAsync(CancellationToken.None);
            return true;
        }
        catch (DbUpdateException)
        {
            return false;
        }
        finally
        {
            context.Entry(approval).State = EntityState.Detached;
        }
    }

    public Task<SignInApproval?> FindAsync(Guid linkId, Guid attemptId, CancellationToken cancellationToken) =>
        Approvals().FirstOrDefaultAsync(row => row.LinkId == linkId && row.AttemptId == attemptId, cancellationToken);

    public Task<SignInApproval?> FindByReferenceAsync(Guid linkId, string referenceHash, CancellationToken cancellationToken) =>
        Approvals().FirstOrDefaultAsync(row => row.LinkId == linkId && row.ReferenceHash == referenceHash, cancellationToken);

    public async Task<bool> CollectAsync(Guid id, string referenceHash, DateTime collectedUtc, DateTime? endedUtc) =>
        await context.Set<SignInApproval>().Where(row => row.Id == id && row.CollectedUtc == null && row.EndedUtc == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.CollectedUtc, collectedUtc)
                    .SetProperty(row => row.ReferenceHash, referenceHash)
                    .SetProperty(row => row.EndedUtc, endedUtc),
                CancellationToken.None) == 1;

    public Task EndAsync(Guid id, DateTime endedUtc) =>
        context.Set<SignInApproval>().Where(row => row.Id == id && row.EndedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.EndedUtc, endedUtc), CancellationToken.None);

    public Task EndAllAsync(Guid linkId, DateTime endedUtc) =>
        context.Set<SignInApproval>().Where(row => row.LinkId == linkId && row.EndedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.EndedUtc, endedUtc), CancellationToken.None);

    public Task PurgeAsync(DateTime uncollectedUtc, DateTime allUtc) =>
        context.Set<SignInApproval>()
            .Where(row => (row.CollectedUtc == null && row.ApprovedUtc < uncollectedUtc) || row.ApprovedUtc < allUtc)
            .ExecuteDeleteAsync(CancellationToken.None);

    private IQueryable<SignInApproval> Approvals() => context.Set<SignInApproval>().AsNoTracking();
}
