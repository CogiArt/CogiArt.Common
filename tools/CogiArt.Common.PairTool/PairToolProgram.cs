// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.PairTool;

/// <summary>
/// <c>cogiart-pair</c>: for an installer on a PC. It pairs an app with the house by starting the command of each side itself and handing
/// the code over in memory, so no shell, file, command line, screen or log holds it.
/// </summary>
internal static class PairToolProgram
{
    private static async Task<int> Main(string[] args)
    {
        if (PairToolArguments.Parse(args) is not { } arguments)
        {
            await Console.Error.WriteLineAsync(PairToolArguments.Usage);
            return PairToolExitCodes.Usage;
        }

        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, pressed) =>
        {
            // The run ends by itself: it stops the program under way and takes the offer back.
            pressed.Cancel = true;
            stop.Cancel();
        };
        return await new PairingRun(arguments, PairingTimeLimits.Default, Console.Error).RunAsync(stop.Token);
    }
}
