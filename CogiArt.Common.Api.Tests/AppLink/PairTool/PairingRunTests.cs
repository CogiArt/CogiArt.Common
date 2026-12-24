// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Tests.AppLink.SignIn;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.PairTool;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.PairTool;

/// <summary>
/// The pair tool between a house and an app of throwaway data: real processes, the real exchange with the house's server on a loopback
/// port. Whatever goes wrong, the house is left without a connection the app does not use, and the code appears nowhere.
/// </summary>
[TestFixture]
[Category("Integration")]
[NonParallelizable]
public sealed class PairingRunTests
{
    private const string CodeStart = "cogiart-link1";
    private static readonly PairingTimeLimits Limits = new(TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));

    private string _keys = null!;
    private WebApplication _house = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _keys = Directory.CreateTempSubdirectory("kc-pair-tool-").FullName;
        var address = $"http://127.0.0.1:{FreePort()}";
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseKestrel().UseUrls(address);
        builder.Logging.ClearProviders();
        PairToolApps.AddHouse(builder.Services, TestDatabase.ConnectionString, _keys, address);
        _house = builder.Build();
        _house.UseAuthentication();
        _house.UseAuthorization();
        _house.MapCogiArtCommonAppLinkSource(
            TestOwnerAuthenticationHandler.SchemeName, KcAppLinkFreshSignIn.Policy(AppLinkTestSignIn.FreshPolicy), (_, _) => { });
        await _house.StartAsync();
        Environment.SetEnvironmentVariable(PairToolApps.DatabaseVariable, TestDatabase.ConnectionString);
        Environment.SetEnvironmentVariable(PairToolApps.KeysVariable, _keys);
        Environment.SetEnvironmentVariable(PairToolApps.AddressVariable, address);
        Behave();
    }

    [TearDown]
    public async Task TearDown()
    {
        foreach (var name in new[] { PairToolApps.DatabaseVariable, PairToolApps.KeysVariable, PairToolApps.AddressVariable })
        {
            Environment.SetEnvironmentVariable(name, null);
        }

        Behave();
        await _house.DisposeAsync();
        Directory.Delete(_keys, recursive: true);
    }

    [Test]
    public async Task Both_sides_hold_the_same_connection_and_pairing_again_replaces_it()
    {
        await ShouldEndAsync(PairToolExitCodes.Paired);
        var first = (await LinksAsync()).ShouldHaveSingleItem();
        first.State.ShouldBe(AppLinkClientState.Active);
        (await AppLinkIdAsync()).ShouldBe(first.Id);

        await ShouldEndAsync(PairToolExitCodes.Paired);

        var active = (await LinksAsync()).Where(link => link.State == AppLinkClientState.Active).ShouldHaveSingleItem();
        active.Id.ShouldNotBe(first.Id);
        (await AppLinkIdAsync()).ShouldBe(active.Id);
    }

    [Test]
    public async Task An_app_that_refuses_before_it_takes_the_code_keeps_its_earlier_connection_and_no_code_waits()
    {
        await ShouldEndAsync(PairToolExitCodes.Paired);
        Behave(app: PairToolApps.FailsFirst);

        await ShouldEndAsync(PairToolExitCodes.NotReady);

        (await LinksAsync()).ShouldHaveSingleItem().State.ShouldBe(AppLinkClientState.Active);
    }

    [Test]
    public async Task An_app_that_fails_after_it_took_the_code_leaves_no_connection_at_the_house()
    {
        Behave(app: PairToolApps.FailsAfter);

        await ShouldEndAsync(PairToolExitCodes.Failed);

        (await LinksAsync()).ShouldHaveSingleItem().State.ShouldBe(AppLinkClientState.Revoked);
    }

    [Test]
    public async Task An_app_that_does_not_end_is_stopped_and_leaves_no_connection_at_the_house()
    {
        Behave(app: PairToolApps.HangsAfter);

        await ShouldEndAsync(PairToolExitCodes.Stopped, Limits with { Link = TimeSpan.FromSeconds(15) });

        (await LinksAsync()).ShouldAllBe(link => link.State == AppLinkClientState.Revoked);
    }

    [Test]
    public async Task A_run_that_is_stopped_takes_the_offer_back()
    {
        Behave(app: PairToolApps.HangsAfter);
        using var stop = new CancellationTokenSource();
        var run = ShouldEndAsync(PairToolExitCodes.Stopped, stop: stop.Token);
        while (!run.IsCompleted && !(await LinksAsync()).Any(link => link.State == AppLinkClientState.Active))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }

        await stop.CancelAsync();
        await run;

        (await LinksAsync()).ShouldHaveSingleItem().State.ShouldBe(AppLinkClientState.Revoked);
    }

    [Test]
    public async Task When_the_offer_fails_the_app_is_not_asked_and_no_code_waits()
    {
        Behave(house: PairToolApps.FailsAfter);

        await ShouldEndAsync(PairToolExitCodes.Failed);

        (await LinksAsync()).ShouldBeEmpty();
        (await AppLinkIdAsync()).ShouldBeNull();
    }

    [Test]
    public async Task A_house_that_does_not_name_its_offer_gives_the_app_no_code()
    {
        Behave(house: PairToolApps.NamesNoOffer);

        await ShouldEndAsync(PairToolExitCodes.NoCode);

        (await LinksAsync()).ShouldAllBe(link => link.State == AppLinkClientState.Waiting);
        (await AppLinkIdAsync()).ShouldBeNull();
    }

    [Test]
    public async Task An_offer_that_cannot_be_taken_back_is_said()
    {
        Behave(house: PairToolApps.TakesNothingBack, app: PairToolApps.FailsAfter);

        (await ShouldEndAsync(PairToolExitCodes.NotTakenBack)).ShouldContain("Pair again");
    }

    [Test]
    public async Task What_an_app_says_is_passed_on_without_the_code()
    {
        Behave(app: PairToolApps.ShowsTheCode);

        (await ShouldEndAsync(PairToolExitCodes.Failed)).ShouldNotContain(PairToolApps.Shown);

        (await LinksAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_program_that_is_not_there_is_named_and_no_code_waits()
    {
        var missing = new PairingSide("The app", Path.Combine(_keys, "missing.exe"), [], _keys);

        (await ShouldEndAsync(PairToolExitCodes.NotStarted, app: missing)).ShouldContain(missing.Program);

        (await LinksAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task The_program_itself_pairs_and_shows_no_code()
    {
        var tool = typeof(PairingRun).Assembly.Location;
        string[] side = [Dotnet(), typeof(Program).Assembly.Location];
        var start = new ProcessStartInfo(
            Dotnet(),
            [tool, "--name", PairToolApps.AppName, "--return-origin", PairToolApps.ReturnOrigin, "--house-folder", _keys, "--app-folder", _keys,
                "--house", .. side, "--app", .. side])
        {
            RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
        };
        using var process = Process.Start(start).ShouldNotBeNull();
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(2));

        var output = process.StandardOutput.ReadToEndAsync(deadline.Token);
        var error = await process.StandardError.ReadToEndAsync(deadline.Token);
        await process.WaitForExitAsync(deadline.Token);

        process.ExitCode.ShouldBe(PairToolExitCodes.Paired, error);
        (await output).ShouldBeEmpty();
        error.ShouldNotContain(CodeStart);
        (await LinksAsync()).ShouldHaveSingleItem().Id.ShouldBe((await AppLinkIdAsync())!.Value);
    }

    private static void Behave(string? house = null, string? app = null)
    {
        Environment.SetEnvironmentVariable(PairToolApps.HouseVariable, house);
        Environment.SetEnvironmentVariable(PairToolApps.AppVariable, app);
    }

    private async Task<string> ShouldEndAsync(
        int expected, PairingTimeLimits? limits = null, PairingSide? app = null, CancellationToken stop = default)
    {
        PairingSide Side(string name) => new(name, Dotnet(), [typeof(Program).Assembly.Location], _keys);
        await using var messages = new StringWriter();
        var run = new PairingRun(
            new PairToolArguments(PairToolApps.AppName, PairToolApps.ReturnOrigin, Side("The house"), app ?? Side("The app")),
            limits ?? Limits, messages);

        var exitCode = await run.RunAsync(stop);

        var said = messages.ToString();
        exitCode.ShouldBe(expected, said);
        said.ShouldNotContain(CodeStart);
        return said;
    }

    private static string Dotnet() =>
        Path.GetFileNameWithoutExtension(Environment.ProcessPath!).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            ? Environment.ProcessPath!
            : "dotnet";

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static async Task<List<AppLinkClient>> LinksAsync()
    {
        await using var context = TestDatabase.CreateAppLinkSourceContext();
        return await context.Set<AppLinkClient>().AsNoTracking().ToListAsync();
    }

    private static async Task<Guid?> AppLinkIdAsync()
    {
        await using var context = new SignInOnlyTestDbContext(
            new DbContextOptionsBuilder<SignInOnlyTestDbContext>().UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options);
        return (await context.Set<AppLinkSource>().AsNoTracking().SingleOrDefaultAsync())?.LinkId;
    }
}
