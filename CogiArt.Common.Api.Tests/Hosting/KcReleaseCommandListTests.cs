// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

[TestFixture]
public class KcReleaseCommandListTests
{
    private const string Calls = "return await KcPairingCommandLine.RunAsync(app.Services, args);";
    private const string Checks = "return await KcKeyRingCheckCommandLine.RunAsync(args, Configure, Console.Out);";

    [TestCase("APP=demo\nRELEASE_COMMANDS=pairing key-ring-check\n", Calls + Checks, 0)]
    [TestCase("RELEASE_COMMANDS=key-ring-check\n", Checks, 0)]
    [TestCase("RELEASE_COMMANDS=key-ring-check\n", "nothing", 1)]
    [TestCase("RELEASE_COMMANDS=key-ring-check\n", "return await KeyRingCheckCommandLine.RunAsync(args, Console.Out);", 1)]
    [TestCase("RELEASE_COMMANDS=pairing key-ring-check\n", Calls, 1)]
    [TestCase("APP=demo\n", Checks, 1)]
    [TestCase("APP=demo\n", "nothing", 0)]
    [TestCase("RELEASE_COMMANDS=owner-handover owner-mark\n", "nothing", 0)]
    [TestCase("APP=demo\n", Calls, 1)]
    [TestCase("RELEASE_COMMANDS=pairing connections\n", Calls, 1)]
    [TestCase("RELEASE_COMMANDS=pairing other\n", Calls, 1)]
    public void The_entry_has_to_fit_the_command_lines(string appConf, string source, int problems) =>
        KcReleaseCommandList.Problems(appConf, [source]).Count.ShouldBe(problems);
}
