// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.Tests.AppLink;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// With the Auth area on, every area that stores a lasting access warns once at start when its routes are pinned to another scheme than
/// the library's sessions. Nothing is started, the routes are only mapped.
/// </summary>
[TestFixture]
public sealed class OtherOwnerSchemeWarningTests
{
    private static readonly Type[] Areas = [typeof(AppLinkSourceEndpoints), typeof(AppLinkLinkedEndpoints), typeof(McpEndpoints)];

    [TestCaseSource(nameof(Areas))]
    public void Routes_pinned_to_another_scheme_warn_once(Type area)
    {
        var warning = MapAndReadWarnings(area, TestOwnerAuthenticationHandler.SchemeName).ShouldHaveSingleItem();

        warning.ShouldContain("are pinned to another sign-in scheme than Auth.SchemeName");
    }

    [TestCaseSource(nameof(Areas))]
    public void Routes_pinned_to_the_scheme_of_the_library_sessions_do_not_warn(Type area) =>
        MapAndReadWarnings(area, KcAuthOptions.DefaultSchemeName).ShouldBeEmpty();

    private static List<string> MapAndReadWarnings(Type area, string ownerScheme)
    {
        var logs = new LogCapture();
        using var app = Build(logs, area);
        var freshSignIn = ownerScheme == KcAuthOptions.DefaultSchemeName
            ? KcAppLinkFreshSignIn.LibraryAuth
            : KcAppLinkFreshSignIn.Policy(AppLinkTestSignIn.FreshPolicy);

        if (area == typeof(AppLinkSourceEndpoints))
        {
            app.MapCogiArtCommonAppLinkSource(ownerScheme, freshSignIn, (_, _) => { });
        }
        else if (area == typeof(AppLinkLinkedEndpoints))
        {
            app.MapCogiArtCommonAppLinkLinked(ownerScheme, freshSignIn, (_, _) => { });
        }
        else
        {
            app.MapCogiArtCommonMcp(ownerScheme);
        }

        return logs.Entries.Where(entry => entry.Category == area.FullName).Select(entry => entry.Message).ToList();
    }

    private static WebApplication Build(LogCapture logs, Type area)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddDbContext<FullTestDbContext>(
            options => options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        builder.Services.AddAuthorization();
        builder.Services.AddDataProtection();
        builder.Services.AddSingleton<ISharedAiProviderReader>(new FakeSharedProviders());
        builder.Services.AddSingleton<IAppLinkEvents>(new FakeAppLinkEvents());
        builder.Services.AddSingleton<ILoggerProvider>(new CapturingLoggerProvider(logs));
        builder.Services.AddAppLinkTestSignIn();
        builder.Services.AddCogiArtCommon<FullTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Auth.Enabled = true;
            KcAuthOptionsTests.Valid(options.Auth);
            TurnOn(options, area);
        });
        return builder.Build();
    }

    private static void TurnOn(CogiArtCommonOptions options, Type area)
    {
        if (area == typeof(AppLinkSourceEndpoints))
        {
            options.AppLink.SourceEnabled = true;
            AppLinkSourceHost.Valid(options.AppLink);
        }
        else if (area == typeof(AppLinkLinkedEndpoints))
        {
            options.Llm.Enabled = true;
            options.Llm.SecretPurpose = "tests.llm.v1";
            options.AppLink.LinkedEnabled = true;
            options.AppLink.SecretPurpose = "tests.app-link.v1";
            options.AppLink.AppName = AppLinkLinkedHost.AppName;
        }
        else
        {
            options.Mcp.Enabled = true;
            KcMcpOptionsTests.Valid(options.Mcp);
        }
    }
}
