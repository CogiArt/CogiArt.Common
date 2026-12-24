// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.PairTool;

/// <summary>
/// One pairing: the house offers, and only when its command ended well does the app get the code. Only exit codes decide. Unless the
/// app says that it is paired, the house takes this one offer back, used or not, so it holds no connection the app does not use.
/// </summary>
/// <param name="arguments">Both programs, the app's name and its return origin</param>
/// <param name="limits">How long each program may take</param>
/// <param name="messages">Receives what the programs say, without the code</param>
internal sealed class PairingRun(PairToolArguments arguments, PairingTimeLimits limits, TextWriter messages)
{
    private const int CodeParts = 3;
    private const char CodeSeparator = '.';
    private string? _code;

    internal async Task<int> RunAsync(CancellationToken stop)
    {
        var offer = await ChildProgram.RunAsync(
            arguments.House, [PairingWords.OfferSwitch, arguments.AppName, PairingWords.ReturnOriginSwitch, arguments.ReturnOrigin],
            input: null, limits.Offer, stop);
        _code = Marked(offer, PairingWords.CodeMark);
        var id = Marked(offer, PairingWords.OfferMark);
        await PassOnAsync(arguments.House, offer);
        if (offer.ExitCode != PairToolExitCodes.Paired)
        {
            return await EndAsync(id, CodeOf(offer));
        }

        if (_code is null || !Guid.TryParse(id, out _))
        {
            await messages.WriteLineAsync("The house gave no code this tool can use; its version may be older than this tool. Nothing was paired.");
            return await EndAsync(id, PairToolExitCodes.NoCode);
        }

        var link = await ChildProgram.RunAsync(
            arguments.App, [PairingWords.LinkSwitch], PairingWords.CodeMark + _code, limits.Link, stop);
        await PassOnAsync(arguments.App, link);
        return link.ExitCode == PairToolExitCodes.Paired ? PairToolExitCodes.Paired : await EndAsync(id, CodeOf(link));
    }

    // A run that was stopped still takes the offer back, so the token of the run does not reach here.
    private async Task<int> EndAsync(string? id, int exitCode)
    {
        if (!Guid.TryParse(id, out var offer))
        {
            return exitCode;
        }

        var withdrawn = await ChildProgram.RunAsync(
            arguments.House, [PairingWords.WithdrawSwitch, offer.ToString()], input: null, limits.Withdraw, CancellationToken.None);
        await PassOnAsync(arguments.House, withdrawn);
        if (withdrawn.ExitCode == PairToolExitCodes.Paired)
        {
            return exitCode;
        }

        await messages.WriteLineAsync("The offer could not be taken back: the house may hold a connection the app does not use. Pair again; that ends it.");
        return PairToolExitCodes.NotTakenBack;
    }

    private static int CodeOf(ChildEnd end) => end switch
    {
        { Started: false } => PairToolExitCodes.NotStarted,
        { ExitCode: { } exitCode } => PairToolExitCodes.Of(exitCode),
        _ => PairToolExitCodes.Stopped,
    };

    /// <returns>What follows the mark; null when no line or more than one has it</returns>
    private static string? Marked(ChildEnd end, string mark)
    {
        var lines = end.Output.Where(line => line.StartsWith(mark, StringComparison.Ordinal)).ToList();
        return lines.Count == 1 && lines[0][mark.Length..].Trim() is { Length: > 0 } value ? value : null;
    }

    // Its standard output is never shown: at the house it holds the code.
    private async Task PassOnAsync(PairingSide side, ChildEnd end)
    {
        foreach (var line in end.Messages.Where(line => !HoldsCode(line)))
        {
            await messages.WriteLineAsync(line);
        }

        if (end.ExitCode is null)
        {
            await messages.WriteLineAsync(end.Started
                ? $"{side.Name} did not end in time or was stopped."
                : $"{side.Name} could not be started: {side.Program}");
        }
    }

    private bool HoldsCode(string line)
    {
        // The last part alone is the secret.
        var parts = _code?.Split(CodeSeparator, CodeParts);
        return line.Contains(PairingWords.CodeMark, StringComparison.Ordinal)
            || (parts is not null && line.Contains(parts[^1], StringComparison.Ordinal));
    }
}
