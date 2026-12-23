// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

[TestFixture]
public class LibrarySourcePortsTests
{
    [Test]
    public void The_library_ports_are_registered_without_replacing_the_apps_own()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ISharedAiProviderReader>(new FakeSharedProviders());

        services.AddCogiArtCommonLibrarySourcePorts();

        services.Single(descriptor => descriptor.ServiceType == typeof(ISharedAiProviderReader))
            .ImplementationInstance.ShouldBeOfType<FakeSharedProviders>();
        services.Single(descriptor => descriptor.ServiceType == typeof(IAppLinkEvents))
            .ImplementationType.ShouldBe(typeof(SignInLogAppLinkEvents));
    }
}
