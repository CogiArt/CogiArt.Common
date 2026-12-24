// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>One command line of a command that runs the key ring check.</summary>
/// <param name="Args">The command line, the switch first; it passes the command's usage check</param>
/// <param name="Run">Runs the command class with these arguments and returns the exit code; the writer receives the error console</param>
internal sealed record CommandCase(string[] Args, Func<IServiceProvider, TextWriter, Task<int>> Run)
{
    internal string Switch => Args[0];

    internal string Name => string.Join(' ', Args);
}
