// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

[TestFixture]
public class KcReleaseCommandListTests
{
    private const string Calls = "return await KcPairingCommandLine.RunAsync(app.Services, args);";

    [TestCase("APP=demo\nRELEASE_COMMANDS=pairing key-ring-check\n", Calls, 0)]
    [TestCase("APP=demo\n", "nothing", 0)]
    [TestCase("RELEASE_COMMANDS=owner-handover owner-mark\n", "nothing", 0)]
    [TestCase("APP=demo\n", Calls, 1)]
    [TestCase("RELEASE_COMMANDS=pairing connections\n", Calls, 1)]
    [TestCase("RELEASE_COMMANDS=pairing other\n", Calls, 1)]
    public void The_entry_has_to_fit_the_command_lines(string appConf, string source, int problems) =>
        KcReleaseCommandList.Problems(appConf, [source]).Count.ShouldBe(problems);
}
