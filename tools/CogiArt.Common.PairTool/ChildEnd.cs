// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.PairTool;

/// <summary>How a started program ended.</summary>
/// <param name="ExitCode">Its exit code; null when it did not start or was stopped</param>
/// <param name="Started">False when the system could not start it</param>
/// <param name="Output">The lines of its standard output so far; they can hold the code</param>
/// <param name="Messages">The lines of its error stream so far</param>
internal sealed record ChildEnd(int? ExitCode, bool Started, IReadOnlyList<string> Output, IReadOnlyList<string> Messages)
{
    internal static readonly ChildEnd NotStarted = new(null, Started: false, [], []);
}
