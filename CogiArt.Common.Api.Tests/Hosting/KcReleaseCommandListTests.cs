// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

[TestFixture]
public class KcReleaseCommandListTests
{
    private const string Calls = "return await KcPairingCommandLine.RunAsync(app.Services, args);";
    private const string Checks = "return await KcKeyRingCheckCommandLine.RunAsync(args, Configure, Console.Out);";
    private const string OwnerCalls = "return await KcOwnerCommandLine.RunAsync(app.Services, args);";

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

    [TestCase("RELEASE_COMMANDS=way-back emergency-link\nHOUSE_SIGN_IN_SETTING=Auth__SignInAtHouse\n", OwnerCalls, 0)]
    [TestCase("RELEASE_COMMANDS=way-back\nHOUSE_SIGN_IN_SETTING=Auth__SignInAtHouse\n", OwnerCalls, 1)]
    [TestCase("APP=demo\nHOUSE_SIGN_IN_SETTING=Auth__SignInAtHouse\n", OwnerCalls, 2)]
    [TestCase("APP=demo\nHOUSE_SIGN_IN_SETTING=\n", OwnerCalls, 0)]
    [TestCase("APP=demo\n# HOUSE_SIGN_IN_SETTING=Auth__SignInAtHouse\n", OwnerCalls, 0)]
    [TestCase("APP=demo\nIS_HOUSE=yes\n", OwnerCalls, 0)]
    [TestCase("APP=demo\nHOUSE_SIGN_IN_SETTING=Auth__SignInAtHouse\n", "nothing", 0)]
    public void An_app_that_signs_in_at_a_house_has_to_list_the_way_back_and_the_emergency_links(string appConf, string source, int problems) =>
        KcReleaseCommandList.Problems(appConf, [source]).Count.ShouldBe(problems);
}
