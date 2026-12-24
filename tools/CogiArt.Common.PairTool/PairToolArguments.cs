// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.PairTool;

/// <summary>The command line of the tool. Everything after a program belongs to that program.</summary>
/// <param name="AppName">The name the app gives itself at the house</param>
/// <param name="ReturnOrigin">The address the browser comes back to</param>
/// <param name="House">The program of the house</param>
/// <param name="App">The program of the app</param>
internal sealed record PairToolArguments(string AppName, string ReturnOrigin, PairingSide House, PairingSide App)
{
    private const string NameSwitch = "--name";
    private const string HouseFolderSwitch = "--house-folder";
    private const string AppFolderSwitch = "--app-folder";
    private const string HouseSwitch = "--house";
    private const string AppSwitch = "--app";
    private const string HouseText = "The house";
    private const string AppText = "The app";
    private const int PairLength = 2;

    internal const string Usage =
        "Usage: cogiart-pair --name <app> --return-origin <origin> [--house-folder <folder>] [--app-folder <folder>] " +
        "--house <program> [arguments] --app <program> [arguments]. Without a folder a program runs in the folder it lies in; " +
        "a program without a path needs one.";

    /// <returns>Null when the command line is not of this form</returns>
    internal static PairToolArguments? Parse(string[] args)
    {
        var house = Array.IndexOf(args, HouseSwitch);
        var app = house < 0 ? -1 : Array.IndexOf(args, AppSwitch, house);
        if (app < 0 || house % PairLength != 0)
        {
            return null;
        }

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in args[..house].Chunk(PairLength))
        {
            if (pair[0] is not (NameSwitch or PairingWords.ReturnOriginSwitch or HouseFolderSwitch or AppFolderSwitch)
                || string.IsNullOrWhiteSpace(pair[1]) || !values.TryAdd(pair[0], pair[1]))
            {
                return null;
            }
        }

        return values.TryGetValue(NameSwitch, out var name) && values.TryGetValue(PairingWords.ReturnOriginSwitch, out var origin)
            && Side(HouseText, args[(house + 1)..app], values.GetValueOrDefault(HouseFolderSwitch)) is { } houseSide
            && Side(AppText, args[(app + 1)..], values.GetValueOrDefault(AppFolderSwitch)) is { } appSide
            ? new PairToolArguments(name, origin, houseSide, appSide)
            : null;
    }

    private static PairingSide? Side(string name, string[] line, string? folder)
    {
        if (line.Length == 0 || string.IsNullOrWhiteSpace(line[0]))
        {
            return null;
        }

        folder ??= Path.IsPathFullyQualified(line[0]) ? Path.GetDirectoryName(line[0]) : null;
        return string.IsNullOrEmpty(folder) ? null : new PairingSide(name, line[0], line[1..], folder);
    }
}
