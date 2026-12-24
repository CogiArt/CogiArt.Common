// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Common.Api.Tests.Architecture;

/// <summary>
/// Every command of the app's command line passes the shared key ring check: a library source file named <c>…CommandLine.cs</c>, or
/// one that answers <c>IsRequested(string[])</c>, calls it.
/// </summary>
[TestFixture]
public class CommandKeyRingGuardTests
{
    private const string CommandFileSuffix = "CommandLine.cs";
    private const string CommandMember = "bool IsRequested(string[]";
    private const string SharedCheckCall = "KcCommandKeyRingCheck.RefusesAsync(";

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
        commands.Where(path => !File.ReadAllText(path).Contains(SharedCheckCall, StringComparison.Ordinal))
            .Select(RepositoryPaths.Relative)
            .ShouldBeEmpty();
    }
}
