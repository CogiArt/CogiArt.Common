// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Setup;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The start step of the setup code: a database that cannot be read is logged and the start goes on in the local mode, but stops the
/// start in the server mode (the authenticator rule must not be skipped).
/// </summary>
[TestFixture]
public class SetupCodeStartupServiceTests
{
    [Test]
    public async Task An_unreadable_owner_state_stops_the_start_in_the_server_mode()
    {
        var service = Service(KcHostingMode.Server);

        await Should.ThrowAsync<InvalidOperationException>(() => service.StartAsync(CancellationToken.None));
    }

    [Test]
    public async Task An_unreadable_owner_state_is_logged_in_the_local_mode() =>
        await Should.NotThrowAsync(() => Service(KcHostingMode.Local).StartAsync(CancellationToken.None));

    private static SetupCodeStartupService Service(KcHostingMode mode)
    {
        var options = new CogiArtCommonOptions();
        options.Hosting.Mode = mode;
        options.Auth.Enabled = true;
        options.Auth.RequireSetupCode = true;
        var services = new ServiceCollection();
        services.AddScoped<IOwnerAccountRepository, FailingOwnerAccountRepository>();
        var provider = services.BuildServiceProvider();
        return new SetupCodeStartupService(
            provider.GetRequiredService<IServiceScopeFactory>(), new RequiredSetupCodeGate(), Options.Create(options),
            NullLogger<SetupCodeStartupService>.Instance);
    }
}