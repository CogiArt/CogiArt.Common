// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Xml.Linq;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>The refusals of the way back: each one changes nothing and has its own exit code.</summary>
[TestFixture]
public class OwnerWayBackCommandTests
{
    [TestCase(false, false, false, KcOwnerCommandLine.NoSuchSideExitCode)]
    [TestCase(true, true, false, KcOwnerCommandLine.NotReadyExitCode)]
    [TestCase(true, false, true, KcOwnerCommandLine.NotReadyExitCode)]
    [TestCase(true, false, false, KcOwnerCommandLine.SucceededExitCode)]
    public async Task A_refused_way_back_changes_nothing(bool canSignInAtHouse, bool olderDatabase, bool unreadableKeys, int exitCode)
    {
        var reset = new Reset(canSignInAtHouse, olderDatabase);
        var services = new ServiceCollection()
            .AddSingleton<IOwnerReset>(reset)
            .AddSingleton(Options.Create(new CogiArtCommonOptions()))
            .Configure<CogiArtCommonOptions>(_ => { });
        if (unreadableKeys)
        {
            services.Configure<KeyManagementOptions>(options => options.XmlRepository = new UnreadableRepository());
        }

        await using var provider = services.BuildServiceProvider();
        using var output = new StringWriter();
        using var error = new StringWriter();

        (await KcOwnerCommandLine.RunAsync(
            provider, [KcOwnerCommandLine.WayBackSwitch, KcOwnerCommandLine.ConfirmSwitch], output, error)).ShouldBe(exitCode);

        reset.Returned.ShouldBe(exitCode == KcOwnerCommandLine.SucceededExitCode);
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public async Task An_owner_of_an_app_without_any_trace_of_a_house_is_warned_first(bool houseTrace, bool warned)
    {
        await using var provider = new ServiceCollection()
            .AddSingleton<IOwnerReset>(new Reset(true, false, houseTrace))
            .AddSingleton(Options.Create(new CogiArtCommonOptions()))
            .Configure<CogiArtCommonOptions>(_ => { })
            .BuildServiceProvider();
        using var output = new StringWriter();
        using var error = new StringWriter();

        await KcOwnerCommandLine.RunAsync(provider, [KcOwnerCommandLine.WayBackSwitch], output, error);

        output.ToString().Contains(KcOwnerCommandLine.WayBackNoHouse).ShouldBe(warned);
    }

    [TestCase(true, "After the app is connected to the house again check")]
    [TestCase(false, "After the new setup check")]
    public async Task The_reset_names_the_next_step_that_exists(bool atHouse, string nextStep)
    {
        var options = new CogiArtCommonOptions();
        options.Auth.SignInAtHouse = atHouse;
        await using var provider = new ServiceCollection()
            .AddSingleton<IOwnerReset>(new Reset(true, false))
            .AddSingleton(Options.Create(options))
            .Configure<CogiArtCommonOptions>(_ => { })
            .BuildServiceProvider();
        using var output = new StringWriter();
        using var error = new StringWriter();

        await KcOwnerCommandLine.RunAsync(provider, [KcOwnerCommandLine.ResetSwitch], output, error);

        output.ToString().ShouldContain(nextStep);
        output.ToString().Contains("new setup").ShouldBe(!atHouse);
    }

    private sealed class Reset(bool canSignInAtHouse, bool olderDatabase, bool houseTrace = true) : IOwnerReset
    {
        public bool Returned { get; private set; }

        public string DatabaseName => "test";

        public bool CanSignInAtHouse => canSignInAtHouse;

        public Task<bool> OwnerExistsAsync(CancellationToken cancellationToken) => Task.FromResult(true);

        public Task<OwnerOrigin> OwnerOriginAsync(CancellationToken cancellationToken) => Task.FromResult(OwnerOrigin.Own);

        public Task<bool> ResetAsync(DateTime occurredUtc) => throw new InvalidOperationException("The way back must not reset.");

        public Task<bool> HasHouseTraceAsync(CancellationToken cancellationToken) => Task.FromResult(houseTrace);

        public Task<bool> HasPendingMigrationsAsync(CancellationToken cancellationToken) => Task.FromResult(olderDatabase);

        public Task ReturnFromHouseAsync(DateTime occurredUtc)
        {
            Returned = true;
            return Task.CompletedTask;
        }
    }

    private sealed class UnreadableRepository : IXmlRepository
    {
        public IReadOnlyCollection<XElement> GetAllElements() => throw new IOException("The ring cannot be read.");

        public void StoreElement(XElement element, string friendlyName) => throw new InvalidOperationException("Nothing is written.");
    }
}
