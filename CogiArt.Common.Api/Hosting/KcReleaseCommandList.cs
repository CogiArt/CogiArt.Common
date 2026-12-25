// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// For a guard test of an app: whether the RELEASE_COMMANDS entry of its deploy/app.conf fits the command lines its sources call.
/// The server scripts run a switch only when the entry lists its set, and a program that is asked a switch it does not handle starts
/// as a server. An app whose entry names a house sign-in setting (<c>HOUSE_SIGN_IN_SETTING</c>) signs in at a house: with the owner
/// command line it has to list the way back and the emergency links, else a rollback would not end the latter.
/// </summary>
public static class KcReleaseCommandList
{
    private const string Key = "RELEASE_COMMANDS=";
    private const string Pairing = "pairing";
    private const string Connections = "connections";
    private const string KeyRingCheck = "key-ring-check";
    private const string WayBack = "way-back";
    private const string EmergencyLink = "emergency-link";
    private const string OwnerHandover = "owner-handover";
    private const string OwnerMark = "owner-mark";
    private const string OwnerCommandLine = "KcOwnerCommandLine";
    private const string HouseKey = "HOUSE_SIGN_IN_SETTING=";

    private static readonly (string Set, string[] CommandLines)[] Known =
    [
        (Pairing, ["KcPairingCommandLine"]),
        (Connections, ["KcAppTokenCommandLine", "KcAppConnectionCommandLine"]),
        (KeyRingCheck, [nameof(KcKeyRingCheckCommandLine)]),
    ];

    /// <param name="appConf">The text of the app's deploy/app.conf</param>
    /// <param name="sources">The texts of the app project's source files</param>
    /// <returns>One sentence per difference; empty when the entry fits. The two words of the owner handover are
    /// accepted unverified</returns>
    public static IReadOnlyList<string> Problems(string appConf, IReadOnlyCollection<string> sources)
    {
        var line = Entry(appConf, Key);
        var listed = line?.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? [];
        var problems = listed.Except([Pairing, Connections, KeyRingCheck, WayBack, EmergencyLink, OwnerHandover, OwnerMark]).Select(set => $"RELEASE_COMMANDS lists the unknown set {set}.")
            .ToList();
        foreach (var (set, commandLines) in Known)
        {
            var called = commandLines.Any(name => sources.Any(source => source.Contains(name + ".RunAsync", StringComparison.Ordinal)));
            if (called != listed.Contains(set))
            {
                problems.Add(called
                    ? $"The app calls the {set} commands, but RELEASE_COMMANDS does not list {set}."
                    : $"RELEASE_COMMANDS lists {set}, but no source calls {string.Join(" or ", commandLines)}.");
            }
        }

        // Both come with the owner command line, and only an app that signs in at a house wants them listed.
        var ownerCommands = sources.Any(source => source.Contains(OwnerCommandLine + ".RunAsync", StringComparison.Ordinal));
        if (ownerCommands && !string.IsNullOrEmpty(Entry(appConf, HouseKey)))
        {
            problems.AddRange(new[] { WayBack, EmergencyLink }.Except(listed)
                .Select(set => $"The app signs in at a house, but RELEASE_COMMANDS does not list {set}."));
        }

        if (!ownerCommands)
        {
            problems.AddRange(listed.Intersect([WayBack, EmergencyLink])
                .Select(set => $"RELEASE_COMMANDS lists {set}, but no source calls {OwnerCommandLine}."));
        }

        return problems;
    }

    private static string? Entry(string appConf, string key) =>
        appConf.Split('\n').Select(text => text.Trim()).LastOrDefault(text => text.StartsWith(key, StringComparison.Ordinal))?[key.Length..];
}
