// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.Tests.Hosting;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Architecture;

/// <summary>
/// Every command of the app's command line passes the shared key ring check: a library source file named <c>…CommandLine.cs</c>, or
/// one that answers <c>IsRequested(string[])</c>, calls it. A call somewhere in a file does not show that every switch passes it, so
/// every switch of the library is listed in <see cref="CommandSwitches"/>, where each command is also run.
/// </summary>
[TestFixture]
public partial class CommandKeyRingGuardTests
{
    private const string CommandFileSuffix = "CommandLine.cs";
    private const string CommandMember = "bool IsRequested(string[]";
    private const string SharedCheckCall = "KcCommandKeyRingCheck.RefusesAsync(";

    // The check itself: read-only, and it runs before the app's host, so there is nothing to refuse.
    private const string TheCheckItself = "KcKeyRingCheckCommandLine.cs";

    private static readonly string[] KnownCommands =
        ["KcAppConnectionCommandLine.cs", "KcAppTokenCommandLine.cs", "KcOwnerCommandLine.cs", "KcPairingCommandLine.cs"];

    [Test]
    public void Every_command_line_class_runs_the_shared_key_ring_check()
    {
        var sources = RepositoryPaths.LibrarySourceFiles().ToDictionary(RepositoryPaths.Relative, File.ReadAllText);

        KnownCommands.ShouldBeSubsetOf(Commands(sources).Select(path => Path.GetFileName(path)!).ToArray());
        CommandsWithoutTheCheck(sources).ShouldBeEmpty();
    }

    // Why the rule by file stays beside the lists of switches: a command class without a switch of its own appears in no list.
    [Test]
    public void A_command_line_class_without_a_new_switch_is_found_by_its_file_only()
    {
        const string path = "Probe/ProbeCommandLine.cs";
        const string text = "public static bool IsRequested(string[] args) => args is [KcOwnerCommandLine.ResetSwitch];";

        SwitchLiteral().Matches(text).ShouldBeEmpty();
        CommandsWithoutTheCheck(new Dictionary<string, string> { [path] = text }).ShouldBe([path]);
    }

    [Test]
    public void Every_switch_of_the_library_is_in_exactly_one_list()
    {
        var inSources = RepositoryPaths.LibrarySourceFiles()
            .SelectMany(path => SwitchLiteral().Matches(File.ReadAllText(path)).Select(match => match.Groups[1].Value))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();
        var listed = CommandSwitches.CheckedSwitches
            .Concat(CommandSwitches.Additions)
            .Concat(CommandSwitches.Exceptions.Keys)
            .Order(StringComparer.Ordinal)
            .ToList();

        listed.ShouldBe(inSources);
        CommandSwitches.Exceptions.Values.ShouldAllBe(reason => !string.IsNullOrWhiteSpace(reason));
        foreach (var (command, reason) in CommandSwitches.VerbExceptions)
        {
            CommandSwitches.CheckedSwitches.ShouldContain(command.Split(' ')[0]);
            CommandSwitches.CaseNames.ShouldNotContain(command);
            reason.ShouldNotBeNullOrWhiteSpace();
        }
    }

    private static IEnumerable<string> Commands(IReadOnlyDictionary<string, string> sources) => sources
        .Where(source => source.Key.EndsWith(CommandFileSuffix, StringComparison.Ordinal)
            || source.Value.Contains(CommandMember, StringComparison.Ordinal))
        .Select(source => source.Key);

    private static IEnumerable<string> CommandsWithoutTheCheck(IReadOnlyDictionary<string, string> sources) => Commands(sources)
        .Where(path => Path.GetFileName(path) != TheCheckItself && !sources[path].Contains(SharedCheckCall, StringComparison.Ordinal));

    [GeneratedRegex("\"(--[a-z][a-z0-9-]*)\"")]
    private static partial Regex SwitchLiteral();
}
