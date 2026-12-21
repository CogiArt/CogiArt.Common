// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Demo.Api.DemoMcp;

/// <summary>
/// The demo's notes, in memory (a restart brings the three starting notes back). Thread-safe.
/// </summary>
public sealed class DemoNotes
{
    private readonly Lock _gate = new();
    private readonly List<DemoNote> _notes =
    [
        new(1, "Order coffee for the team meeting."),
        new(2, "Call the plumber about the kitchen sink."),
        new(3, "Prepare the quarterly report draft."),
    ];

    public IReadOnlyList<DemoNote> All()
    {
        lock (_gate)
        {
            return [.. _notes];
        }
    }

    /// <param name="id">The note's number</param>
    /// <returns>True when the note existed and is gone now</returns>
    public bool Delete(int id)
    {
        lock (_gate)
        {
            return _notes.RemoveAll(note => note.Id == id) > 0;
        }
    }
}
