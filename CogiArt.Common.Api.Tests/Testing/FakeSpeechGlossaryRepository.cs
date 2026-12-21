// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Glossary;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// Holds the owner's name list entries in memory, lists them ordered by term like the real repository and can pretend that an entry
/// vanished between the read and the write, so a service test sees what was stored without a database.
/// </summary>
internal sealed class FakeSpeechGlossaryRepository : ISpeechGlossaryRepository
{
    internal List<SpeechGlossaryEntry> Entries { get; } = [];

    internal bool LoseUpdates { get; set; }

    public Task<IReadOnlyList<SpeechGlossaryEntry>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<SpeechGlossaryEntry>>(
            Entries.OrderBy(entry => entry.Term, StringComparer.OrdinalIgnoreCase).ThenBy(entry => entry.Id).ToList());

    public Task AddAsync(SpeechGlossaryEntry entry, CancellationToken cancellationToken)
    {
        Entries.Add(entry);
        return Task.CompletedTask;
    }

    public Task<bool> UpdateAsync(
        Guid id, string term, IReadOnlyList<string> mishearings, DateTime updatedUtc, CancellationToken cancellationToken)
    {
        var entry = Entries.SingleOrDefault(candidate => candidate.Id == id);
        if (entry is null || LoseUpdates)
        {
            return Task.FromResult(false);
        }

        entry.Term = term;
        entry.Mishearings = [.. mishearings];
        entry.UpdatedUtc = updatedUtc;
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Entries.RemoveAll(entry => entry.Id == id) == 1);
}
