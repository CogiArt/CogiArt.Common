// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Install;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// Takes the background installation of the speech models out of a test host, or puts it back. A started host would otherwise run
/// a pass against the test's speech address and change the shared installation state and the log while the test runs; the hosts of
/// tests that are not about the installer leave it out, the installer's own host tests put it back.
/// </summary>
internal static class ModelInstallerRegistration
{
    internal static IServiceCollection WithoutModelInstaller(this IServiceCollection services)
    {
        foreach (var descriptor in services.Where(IsInstaller).ToList())
        {
            services.Remove(descriptor);
        }

        return services;
    }

    internal static IServiceCollection WithModelInstaller(this IServiceCollection services)
    {
        if (!services.Any(IsInstaller))
        {
            services.AddHostedService<SpeechModelInstallService>();
        }

        return services;
    }

    private static bool IsInstaller(ServiceDescriptor descriptor) =>
        descriptor.ServiceType == typeof(IHostedService) && descriptor.ImplementationType == typeof(SpeechModelInstallService);
}