// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.PairTool;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.PairTool;

/// <summary>The tool's command line, and that its words are the library's.</summary>
[TestFixture]
public sealed class PairToolArgumentsTests
{
    private static readonly string Folder = Path.Combine(Path.GetTempPath(), "example app");
    private static readonly string Program = Path.Combine(Folder, "app.exe");

    [Test]
    public void Each_program_keeps_its_own_arguments_and_runs_in_its_folder()
    {
        var parsed = PairToolArguments.Parse(
            ["--name", "Notes", "--return-origin", "http://127.0.0.1:5100", "--house-folder", "somewhere",
                "--house", "dotnet", "house.dll", "--name", "--app", Program, "--as", "service"]).ShouldNotBeNull();

        parsed.AppName.ShouldBe("Notes");
        parsed.House.Program.ShouldBe("dotnet");
        parsed.House.Arguments.ShouldBe(["house.dll", "--name"]);
        parsed.House.Folder.ShouldBe("somewhere");
        parsed.App.Arguments.ShouldBe(["--as", "service"]);
        parsed.App.Folder.ShouldBe(Folder);
    }

    [TestCase("")]
    [TestCase("--name N --return-origin O --house h")]
    [TestCase("--name N --return-origin O --house-folder f --app-folder f --house --app a")]
    [TestCase("--name N --return-origin O --house-folder f --app-folder f --house h --app")]
    [TestCase("--name N --house-folder f --app-folder f --house h --app a")]
    [TestCase("--name N --name N --return-origin O --house-folder f --app-folder f --house h --app a")]
    [TestCase("--name N --return-origin O --code c --house-folder f --app-folder f --house h --app a")]
    [TestCase("--name N --return-origin O --house-folder f --app-folder --house h --app a")]
    [TestCase("--name N --return-origin O --house h --app a")]
    public void Anything_else_is_refused(string line) =>
        PairToolArguments.Parse(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ShouldBeNull();

    [Test]
    public void The_words_and_exit_codes_are_those_of_the_pairing_commands()
    {
        PairingWords.OfferSwitch.ShouldBe(KcPairingCommandLine.OfferSwitch);
        PairingWords.ReturnOriginSwitch.ShouldBe(KcPairingCommandLine.ReturnOriginSwitch);
        PairingWords.LinkSwitch.ShouldBe(KcPairingCommandLine.LinkSwitch);
        PairingWords.WithdrawSwitch.ShouldBe(KcPairingCommandLine.WithdrawSwitch);
        PairingWords.CodeMark.ShouldBe(AppLinkPairingCodeLine.Mark);
        PairingWords.OfferMark.ShouldBe(AppLinkPairingCodeLine.OfferMark);
        PairToolExitCodes.Paired.ShouldBe(KcPairingCommandLine.SucceededExitCode);
        PairToolExitCodes.Failed.ShouldBe(KcPairingCommandLine.FailedExitCode);
        PairToolExitCodes.Usage.ShouldBe(KcPairingCommandLine.UsageExitCode);
        PairToolExitCodes.NotReady.ShouldBe(KcPairingCommandLine.NotReadyExitCode);
        PairToolExitCodes.NoCode.ShouldBe(KcPairingCommandLine.NoSecretExitCode);
        PairToolExitCodes.NoSuchSide.ShouldBe(KcPairingCommandLine.NoSuchSideExitCode);
    }
}
