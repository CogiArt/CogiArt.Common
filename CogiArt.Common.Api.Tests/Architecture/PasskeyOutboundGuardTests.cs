// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Auth;
using Fido2NetLib;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Architecture;

/// <summary>
/// Passkeys are checked without a request to anywhere: an app with passkeys switched on has no metadata service of the WebAuthn package
/// in its container, no other service of that package and no HTTP client for it, and no source of the library names one.
/// </summary>
[TestFixture]
public class PasskeyOutboundGuardTests
{
    private const string PackagePrefix = "Fido";
    private const string Origin = "http://localhost:5210";
    private static readonly string[] MetadataNames = ["IMetadataService", "MetadataRepository", "MetadataServiceRepository", "AddFido"];

    [Test]
    public void The_container_holds_no_metadata_service_and_no_service_of_the_package()
    {
        var collection = WithPasskeys();
        using var services = collection.BuildServiceProvider();

        collection.ShouldContain(descriptor => descriptor.ServiceType == typeof(PasskeyRelyingParty));
        collection.Where(IsOfThePackage).Select(descriptor => descriptor.ServiceType.FullName).ShouldBeEmpty();
        services.GetService<IMetadataService>().ShouldBeNull();
        services.GetService<IMetadataRepository>().ShouldBeNull();
        services.GetService<IFido2>().ShouldBeNull();
    }

    [Test]
    public void The_container_holds_no_http_client_for_the_package()
    {
        var names = WithPasskeys()
            .Select(descriptor => descriptor.IsKeyedService ? null : descriptor.ImplementationInstance)
            .OfType<ConfigureNamedOptions<HttpClientFactoryOptions>>()
            .Select(options => options.Name ?? string.Empty)
            .ToList();

        names.Where(name => name.Contains(PackagePrefix, StringComparison.OrdinalIgnoreCase)).ShouldBeEmpty();
        names.Except(OutboundPrimaryHandlerGuardTests.LibraryClientNames, StringComparer.Ordinal).ShouldBeEmpty();
    }

    [Test]
    public void No_source_of_the_library_names_a_metadata_service() =>
        RepositoryPaths.LibrarySourceFiles()
            .Where(path => MetadataNames.Any(name => File.ReadAllText(path).Contains(name, StringComparison.Ordinal)))
            .Select(RepositoryPaths.Relative)
            .ShouldBeEmpty();

    [Test]
    public void The_check_sees_a_metadata_service_that_is_registered()
    {
        var collection = WithPasskeys();
        collection.AddSingleton<IMetadataRepository>(_ => new FileSystemMetadataRepository(string.Empty));

        collection.Count(IsOfThePackage).ShouldBe(1);
    }

    private static bool IsOfThePackage(ServiceDescriptor descriptor)
    {
        var implementation = descriptor.IsKeyedService
            ? descriptor.KeyedImplementationType ?? descriptor.KeyedImplementationInstance?.GetType()
            : descriptor.ImplementationType ?? descriptor.ImplementationInstance?.GetType();
        return new[] { descriptor.ServiceType, implementation }.OfType<Type>()
            .SelectMany(type => type.GetGenericArguments().Append(type))
            .Any(type => type.Assembly.GetName().Name!.StartsWith(PackagePrefix, StringComparison.Ordinal));
    }

    private static IServiceCollection WithPasskeys()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddDbContext<PasskeyTestDbContext>(options => options.UseNpgsql());
        builder.Services.AddCogiArtCommon<PasskeyTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Auth.Enabled = true;
            KcAuthOptionsTests.Valid(options.Auth);
            options.Auth.PasskeyOrigin = Origin;
        });
        return builder.Services;
    }
}
