// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>
/// Both sides on the library's own Auth area: they map with its scheme, demand its fresh sign-in on the sensitive routes and leave no
/// owner route without the recovery gate. Nothing is started, only the routes are inspected.
/// </summary>
[TestFixture]
public class AppLinkLibraryAuthTests
{
    [Test]
    public void The_source_demands_the_library_fresh_sign_in_for_a_code()
    {
        using var app = Build(options =>
        {
            options.AppLink.SourceEnabled = true;
            AppLinkSourceHost.Valid(options.AppLink);
        });
        app.MapCogiArtCommonAppLinkSource(KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, (_, _) => { });

        ShouldBeProtected(app, ["POST api/app-link/codes", "POST api/app-link/clients/{clientId:guid}/shared-settings"]);
    }

    [Test]
    public void The_linked_side_demands_the_library_fresh_sign_in_to_connect_and_apply()
    {
        using var app = Build(options =>
        {
            options.Llm.Enabled = true;
            options.Llm.SecretPurpose = "tests.llm.v1";
            options.AppLink.LinkedEnabled = true;
            options.AppLink.SecretPurpose = "tests.app-link.v1";
            options.AppLink.AppName = AppLinkLinkedHost.AppName;
        });
        app.MapCogiArtCommonAppLinkLinked(KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, (_, _) => { });

        ShouldBeProtected(app, ["POST api/app-link/source", "POST api/app-link/source/apply", "POST api/app-link/source/adopt", "POST api/app-link/source/confirm-host"]);
    }

    [Test]
    public void A_source_starts_with_the_library_ports()
    {
        using var app = Build(
            options =>
            {
                options.Llm.Enabled = true;
                options.Llm.SecretPurpose = "tests.llm.v1";
                options.AppLink.SourceEnabled = true;
                AppLinkSourceHost.Valid(options.AppLink);
            },
            services => services.AddCogiArtCommonLibrarySourcePorts());
        using var scope = app.Services.CreateScope();

        _ = app.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        scope.ServiceProvider.GetRequiredService<ISharedAiProviderReader>().ShouldBeOfType<LlmSharedAiProviderReader>();
        scope.ServiceProvider.GetRequiredService<IAppLinkEvents>().ShouldBeOfType<SignInLogAppLinkEvents>();
    }

    [Test]
    public void The_source_warns_when_its_routes_are_pinned_to_another_scheme_than_the_library_sessions()
    {
        MapSourceAndReadWarnings(TestOwnerAuthenticationHandler.SchemeName, KcAppLinkFreshSignIn.Policy(AppLinkTestSignIn.FreshPolicy))
            .ShouldBe([KcAppLinkOptions.OtherOwnerSchemeMessage]);
    }

    [Test]
    public void The_source_does_not_warn_with_the_scheme_of_the_library_sessions()
    {
        MapSourceAndReadWarnings(KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth).ShouldBeEmpty();
    }

    private static List<string> MapSourceAndReadWarnings(string ownerScheme, KcAppLinkFreshSignIn freshSignIn)
    {
        var logs = new LogCapture();
        using var app = Build(
            options =>
            {
                options.AppLink.SourceEnabled = true;
                AppLinkSourceHost.Valid(options.AppLink);
            },
            services =>
            {
                services.AddSingleton<ISharedAiProviderReader>(new FakeSharedProviders());
                services.AddSingleton<IAppLinkEvents>(new FakeAppLinkEvents());
                services.AddSingleton<ILoggerProvider>(new CapturingLoggerProvider(logs));
                services.AddAppLinkTestSignIn();
            });

        app.MapCogiArtCommonAppLinkSource(ownerScheme, freshSignIn, (_, _) => { });

        return logs.Entries.Where(entry => entry.Category == typeof(AppLinkSourceEndpoints).FullName).Select(entry => entry.Message).ToList();
    }

    private static void ShouldBeProtected(WebApplication app, string[] fresh)
    {
        var endpoints = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).ToList();

        endpoints.Where(endpoint => endpoint.Metadata.GetMetadata<KcFreshSignInMetadata>() is not null)
            .Select(KcRecoveryRestriction.RouteKey)
            .ShouldBe(fresh, ignoreOrder: true);
        KcRecoveryRestriction.Ungated(endpoints, KcAuthOptions.DefaultSchemeName).ShouldBeEmpty();
    }

    private static WebApplication Build(Action<CogiArtCommonOptions> side, Action<IServiceCollection>? ports = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddDbContext<FullTestDbContext>(
            options => options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        builder.Services.AddAuthorization();
        builder.Services.AddDataProtection();
        if (ports is null)
        {
            builder.Services.AddSingleton<ISharedAiProviderReader>(new FakeSharedProviders());
            builder.Services.AddSingleton<IAppLinkEvents>(new FakeAppLinkEvents());
        }

        ports?.Invoke(builder.Services);
        builder.Services.AddCogiArtCommon<FullTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Auth.Enabled = true;
            KcAuthOptionsTests.Valid(options.Auth);
            side(options);
        });
        return builder.Build();
    }
}
