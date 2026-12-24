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
        var commands = RepositoryPaths.LibrarySourceFiles()
            .Where(path => path.EndsWith(CommandFileSuffix, StringComparison.Ordinal)
                || File.ReadAllText(path).Contains(CommandMember, StringComparison.Ordinal))
            .ToList();

        KnownCommands.ShouldBeSubsetOf(commands.Select(path => Path.GetFileName(path)!).ToArray());
        commands.Where(path => Path.GetFileName(path) != TheCheckItself)
            .Where(path => !File.ReadAllText(path).Contains(SharedCheckCall, StringComparison.Ordinal))
            .Select(RepositoryPaths.Relative)
            .ShouldBeEmpty();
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

    [GeneratedRegex("\"(--[a-z][a-z0-9-]*)\"")]
    private static partial Regex SwitchLiteral();
}
