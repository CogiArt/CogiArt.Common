// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Source;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Demo.Api.DemoSignIn;

/// <summary>
/// The demo of the shared sign-in, one side per process: the source (owner session, connected apps, approve) or the linked app (start,
/// finish). <c>scripts/demo-sign-in-check.ps1</c> runs both and walks through linking, signing in and signing out. A side also runs
/// root's pairing commands (<see cref="KcPairingCommandLine"/>) or owner commands, such as the emergency link, instead of starting.
/// </summary>
public static class DemoSignInHost
{
    public static async Task<int> RunAsync(WebApplicationBuilder builder, DemoSignInRole role, string[] args)
    {
        var source = role == DemoSignInRole.Source;
        var connectionName = source ? DemoSignInSettings.SourceConnectionName : DemoSignInSettings.LinkedConnectionName;
        var connection = builder.Configuration.GetConnectionString(connectionName)
            ?? throw new InvalidOperationException($"Connection string '{connectionName}' is missing.");
        var address = builder.Configuration[DemoSignInSettings.AddressKey]
            ?? throw new InvalidOperationException($"'{DemoSignInSettings.AddressKey}' is missing.");
        builder.Services.AddDataProtection().SetApplicationName(DemoSettings.DataProtectionApplicationName + connectionName);
        builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        builder.Services.AddAuthorization();
        if (source)
        {
            AddSource(builder.Services, connection, address, builder.Configuration.GetValue<bool>(DemoSignInSettings.FreshProofKey));
        }
        else
        {
            AddLinked(builder.Services, connection, builder.Configuration);
        }

        var app = builder.Build();
        await CreateDatabaseAsync(app, source);
        if (KcPairingCommandLine.IsRequested(args))
        {
            return await KcPairingCommandLine.RunAsync(app.Services, args, Console.In, Console.Out, Console.Error);
        }

        if (KcOwnerCommandLine.IsRequested(args))
        {
            return await KcOwnerCommandLine.RunAsync(app.Services, args, Console.Out, Console.Error);
        }

        app.UseAuthentication();
        app.UseAuthorization();
        app.MapCogiArtCommonAuth((endpoint, kind) =>
        {
            if (kind is KcAuthEndpointKind.AnonymousWrite or KcAuthEndpointKind.OwnerWrite)
            {
                endpoint.AddEndpointFilter<IEndpointConventionBuilder, DemoRequestHeaderFilter>();
            }
        });
        if (source)
        {
            MapSource(app);
        }
        else
        {
            MapLinked(app);
        }

        await app.RunAsync();
        return 0;
    }

    private static void AddSource(IServiceCollection services, string connection, string address, bool freshProof)
    {
        services.AddDbContext<DemoSignInSourceDbContext>(options => DemoDatabase.Configure(options, connection));
        services.AddSingleton<ISharedAiProviderReader, DemoSignInProviders>();
        services.AddSingleton<IAppLinkEvents, DemoSignInProviders>();
        services.AddCogiArtCommon<DemoSignInSourceDbContext>(options =>
        {
            options.Speech.Enabled = false;
            UseAuth(options, DemoSignInSettings.SourceCookie);
            options.AppLink.SourceEnabled = true;
            options.AppLink.FreshProofEnabled = freshProof;
            options.Auth.OwnProofPerAction = freshProof;
            options.AppLink.SecretPurpose = DemoSignInSettings.LinkSecretPurpose;
            options.AppLink.SourceAddress = address;
            options.AppLink.SourceName = DemoSignInSettings.SourceName;
        });
        services.AddCogiArtCommonSignInSource<DemoSignInSourceDbContext>();
    }

    private static void AddLinked(IServiceCollection services, string connection, IConfiguration configuration)
    {
        services.AddDbContext<DemoSignInLinkedDbContext>(options => DemoDatabase.Configure(options, connection));
        services.AddCogiArtCommon<DemoSignInLinkedDbContext>(options =>
        {
            options.Speech.Enabled = false;
            UseAuth(options, DemoSignInSettings.LinkedCookie);
            options.Llm.Enabled = true;
            options.Llm.SecretPurpose = DemoSettings.SecretPurpose;
            options.AppLink.LinkedEnabled = true;
            options.AppLink.ReturnOrigin = configuration[DemoSignInSettings.ReturnOriginKey];
            options.AppLink.EmergencyLinkFile = configuration[DemoSignInSettings.EmergencyLinkFileKey];
            options.AppLink.SecretPurpose = DemoSignInSettings.LinkSecretPurpose;
            options.AppLink.AppName = DemoSignInSettings.AppName;
        });
        services.AddCogiArtCommonSignInLinked<DemoSignInLinkedDbContext>();
    }

    private static void UseAuth(CogiArtCommonOptions options, string cookieName)
    {
        options.Auth.Enabled = true;
        options.Auth.CookieName = cookieName;
        options.Auth.SecretPurpose = DemoSettings.AuthSecretPurpose;
        options.Auth.TotpIssuer = DemoSettings.TotpIssuer;
    }

    private static async Task CreateDatabaseAsync(WebApplication app, bool source)
    {
        await using var scope = app.Services.CreateAsyncScope();
        DbContext context = source
            ? scope.ServiceProvider.GetRequiredService<DemoSignInSourceDbContext>()
            : scope.ServiceProvider.GetRequiredService<DemoSignInLinkedDbContext>();
        await context.Database.EnsureCreatedAsync();
    }

    private static void MapSource(WebApplication app)
    {
        app.MapCogiArtCommonAppLinkSource(KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, RequireDemoHeaderOnWrites);
        app.MapCogiArtCommonSignInSource(RequireDemoHeaderOnWrites);
        app.MapCogiArtCommonSignInRight(KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, RequireDemoHeaderOnWrites);
        if (app.Configuration.GetValue<bool>(DemoSignInSettings.FreshProofKey))
        {
            app.MapCogiArtCommonSignInFresh(KcAuthOptions.DefaultSchemeName, RequireDemoHeaderOnWrites);
        }
        OwnerDemoRoute(app, DemoSignInSettings.SignOutEverywhereRoute, async (ISignInSourceSessions sessions, CancellationToken cancellationToken) =>
        {
            await ((KcOwnerSignInSessions<DemoSignInSourceDbContext>)sessions).SignOutEverywhereAsync(cancellationToken);
            return Results.NoContent();
        });
    }

    private static void MapLinked(WebApplication app)
    {
        app.MapCogiArtCommonLlm(RequireOwnerAndDemoHeader);
        app.MapCogiArtCommonAppLinkLinked(KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, RequireDemoHeaderOnWrites);
        app.MapCogiArtCommonSignInLinked(RequireDemoHeaderOnWrites);
        var sensitive = app.MapPost(DemoSignInSettings.SensitiveRoute, () => Results.NoContent());
        sensitive.RequireScheme(KcAuthOptions.DefaultSchemeName);
        sensitive.AddEndpointFilter<IEndpointConventionBuilder, DemoRequestHeaderFilter>();
        sensitive.RequireFreshOwnerSignIn();
    }

    private static void OwnerDemoRoute(WebApplication app, string route, Delegate handler)
    {
        var endpoint = app.MapPost(route, handler);
        endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName);
        endpoint.AddEndpointFilter<IEndpointConventionBuilder, DemoRequestHeaderFilter>();
    }

    private static void RequireOwnerAndDemoHeader(IEndpointConventionBuilder endpoint, KcEndpointKind kind)
    {
        endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName);
        RequireDemoHeaderOnWrites(endpoint, kind);
    }

    private static void RequireDemoHeaderOnWrites(IEndpointConventionBuilder endpoint, KcEndpointKind kind)
    {
        if (kind != KcEndpointKind.Read)
        {
            endpoint.AddEndpointFilter<IEndpointConventionBuilder, DemoRequestHeaderFilter>();
        }
    }
}
