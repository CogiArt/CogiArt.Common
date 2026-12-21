// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Speech.Glossary;

/// <summary>
/// Reads and changes the name list. Reading answers the app's built-in names (<see cref="KcSpeechOptions.BuiltInGlossary"/>) with the
/// mishearings of every language merged per term and ordered by term, and the owner's entries. Adding is refused once the list holds
/// <see cref="SpeechGlossaryLimits.MaxOwnEntries"/> entries; adding and changing go through <see cref="SpeechGlossaryInputRule"/>; an
/// unknown id is NotFound. The time of a change is the UTC system time.
/// </summary>
/// <param name="repository">Reads and stores the owner's entries</param>
/// <param name="options">The app's built-in name list</param>
/// <param name="time">Names the time of a change</param>
public sealed class SpeechGlossaryService(ISpeechGlossaryRepository repository, IOptions<CogiArtCommonOptions> options, TimeProvider time)
{
    public async Task<SpeechGlossarySummary> GetAsync(CancellationToken cancellationToken)
    {
        var builtIn = options.Value.Speech.BuiltInGlossary
            .GroupBy(rule => rule.Term, StringComparer.Ordinal)
            .Select(group => new SpeechGlossaryBuiltInSummary(
                group.Key, group.SelectMany(rule => rule.Mishearings).Distinct(StringComparer.OrdinalIgnoreCase).ToList()))
            .OrderBy(entry => entry.Term, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var own = (await repository.ListAsync(cancellationToken))
            .Select(entry => new SpeechGlossaryEntrySummary(entry.Id, entry.Term, entry.Mishearings))
            .ToList();
        return new SpeechGlossarySummary(builtIn, own);
    }

    public async Task<SpeechGlossaryWriteResult> AddAsync(SpeechGlossaryEntryInput input, CancellationToken cancellationToken)
    {
        var existing = await repository.ListAsync(cancellationToken);
        if (existing.Count >= SpeechGlossaryLimits.MaxOwnEntries)
        {
            return new SpeechGlossaryWriteResult(SpeechGlossaryWriteOutcome.LimitReached);
        }

        var refused = SpeechGlossaryInputRule.Check(input, existing, null, out var term, out var mishearings);
        if (refused is { } outcome)
        {
            return new SpeechGlossaryWriteResult(outcome);
        }

        var now = time.GetUtcNow().UtcDateTime;
        var entry = new SpeechGlossaryEntry
        {
            Id = Guid.NewGuid(),
            Term = term,
            Mishearings = [.. mishearings],
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        await repository.AddAsync(entry, cancellationToken);
        return new SpeechGlossaryWriteResult(SpeechGlossaryWriteOutcome.Saved, new SpeechGlossaryEntrySummary(entry.Id, term, mishearings));
    }

    public async Task<SpeechGlossaryWriteResult> UpdateAsync(Guid id, SpeechGlossaryEntryInput input, CancellationToken cancellationToken)
    {
        var existing = await repository.ListAsync(cancellationToken);
        if (existing.All(entry => entry.Id != id))
        {
            return new SpeechGlossaryWriteResult(SpeechGlossaryWriteOutcome.NotFound);
        }

        var refused = SpeechGlossaryInputRule.Check(input, existing, id, out var term, out var mishearings);
        if (refused is { } outcome)
        {
            return new SpeechGlossaryWriteResult(outcome);
        }

        var updated = await repository.UpdateAsync(id, term, mishearings, time.GetUtcNow().UtcDateTime, cancellationToken);
        return updated
            ? new SpeechGlossaryWriteResult(SpeechGlossaryWriteOutcome.Saved, new SpeechGlossaryEntrySummary(id, term, mishearings))
            : new SpeechGlossaryWriteResult(SpeechGlossaryWriteOutcome.NotFound);
    }

    /// <summary>Removes one entry; false when there is no such entry.</summary>
    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) => repository.DeleteAsync(id, cancellationToken);
}
