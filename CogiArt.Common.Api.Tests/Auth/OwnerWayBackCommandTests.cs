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
            .AddSingleton(Options.Create(new CogiArtCommonOptions()));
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

    private sealed class Reset(bool canSignInAtHouse, bool olderDatabase) : IOwnerReset
    {
        public bool Returned { get; private set; }

        public string DatabaseName => "test";

        public bool CanSignInAtHouse => canSignInAtHouse;

        public Task<bool> OwnerExistsAsync(CancellationToken cancellationToken) => Task.FromResult(true);

        public Task<bool> ResetAsync(DateTime occurredUtc) => throw new InvalidOperationException("The way back must not reset.");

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
