// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// The key ring belongs to the app: the library never calls <c>AddDataProtection</c>, never sets an application name or a key
/// location, and only consumes the app's <see cref="IDataProtectionProvider"/>. An app's own <see cref="ISecretProtector"/> wins.
/// </summary>
[TestFixture]
public class DataProtectionRegistrationTests
{
    [Test]
    public void AddCogiArtCommon_never_configures_data_protection()
    {
        var services = new ServiceCollection().AddCogiArtCommon<TestDbContext>(options => { options.Llm.Enabled = true; options.Llm.SecretPurpose = "p"; });

        services.ShouldNotContain(descriptor => descriptor.ServiceType == typeof(IDataProtectionProvider));
        services.ShouldNotContain(descriptor => descriptor.ServiceType == typeof(IConfigureOptions<DataProtectionOptions>));
        services.ShouldNotContain(descriptor => descriptor.ServiceType == typeof(IConfigureOptions<KeyManagementOptions>));
        services.ShouldNotContain(descriptor => descriptor.ServiceType == typeof(IPostConfigureOptions<KeyManagementOptions>));
        services.ShouldContain(descriptor => descriptor.ServiceType == typeof(ISecretProtector)
            && descriptor.ImplementationType == typeof(DataProtectionSecretProtector)
            && descriptor.Lifetime == ServiceLifetime.Singleton);
    }

    [Test]
    public void An_app_protector_registered_first_wins()
    {
        var services = new ServiceCollection()
            .AddSingleton<ISecretProtector, AppProtector>()
            .AddCogiArtCommon<TestDbContext>(options => { options.Llm.Enabled = true; options.Llm.SecretPurpose = "p"; });

        services.Where(descriptor => descriptor.ServiceType == typeof(ISecretProtector))
            .Select(descriptor => descriptor.ImplementationType)
            .ShouldBe([typeof(AppProtector)]);
    }

    private sealed class AppProtector : ISecretProtector
    {
        public string Protect(string plainText) => plainText;

        public string Unprotect(string protectedText) => protectedText;
    }
}