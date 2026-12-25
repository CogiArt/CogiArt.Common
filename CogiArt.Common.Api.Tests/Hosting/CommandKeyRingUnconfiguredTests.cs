// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// An app's own command that builds its own services and configures no <see cref="CogiArtCommonOptions"/> has no hosting mode to go by:
/// the key ring check refuses instead of passing as if the app ran in the local mode.
/// </summary>
[TestFixture]
public class CommandKeyRingUnconfiguredTests
{
    [Test]
    public async Task Services_that_configure_no_library_options_are_refused()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddDataProtection();

        var (refused, error) = await CheckAsync(services);

        refused.ShouldBeTrue();
        error.ShouldContain(nameof(CogiArtCommonOptions));
    }

    [Test]
    public async Task Services_that_say_the_local_mode_are_not_refused()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddDataProtection();
        services.Configure<CogiArtCommonOptions>(options => options.Hosting.Mode = KcHostingMode.Local);

        var (refused, error) = await CheckAsync(services);

        refused.ShouldBeFalse(error);
        error.ShouldBeEmpty();
    }

    private static async Task<(bool Refused, string Error)> CheckAsync(IServiceCollection services)
    {
        await using var provider = services.BuildServiceProvider();
        using var error = new StringWriter();
        var refused = await KcCommandKeyRingCheck.RefusesAsync(provider, error);
        return (refused, error.ToString());
    }
}
