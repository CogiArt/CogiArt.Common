// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Speech.Glossary;

/// <summary>
/// Stores the owner's entries of the name list of the speech input. Every write commits at once.
/// </summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class SpeechGlossaryRepository<TContext>(TContext context) : ISpeechGlossaryRepository
    where TContext : DbContext
{
    public async Task<IReadOnlyList<SpeechGlossaryEntry>> ListAsync(CancellationToken cancellationToken) =>
        (await context.Set<SpeechGlossaryEntry>().AsNoTracking().ToListAsync(cancellationToken))
            .OrderBy(entry => entry.Term, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.Id)
            .ToList();

    public async Task AddAsync(SpeechGlossaryEntry entry, CancellationToken cancellationToken)
    {
        context.Set<SpeechGlossaryEntry>().Add(entry);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> UpdateAsync(
        Guid id, string term, IReadOnlyList<string> mishearings, DateTime updatedUtc, CancellationToken cancellationToken)
    {
        var stored = mishearings.ToList();
        return await context.Set<SpeechGlossaryEntry>()
            .Where(entry => entry.Id == id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(entry => entry.Term, term)
                    .SetProperty(entry => entry.Mishearings, stored)
                    .SetProperty(entry => entry.UpdatedUtc, updatedUtc),
                cancellationToken) == 1;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        await context.Set<SpeechGlossaryEntry>().Where(entry => entry.Id == id).ExecuteDeleteAsync(cancellationToken) == 1;
}
