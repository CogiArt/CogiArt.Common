// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Source;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Devices;
using CogiArt.Common.Api.Devices.Endpoints;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.McpClient.Endpoints;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.AppLink;
using CogiArt.Common.Api.Tests.Devices;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.McpClient;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The rules an app attaches to a route of the library (its write guard) answer before the library asks for a fresh sign-in or a proof.
/// Every route of every area that asks for one is called with an app rule that refuses, by an owner whose proof would be refused too;
/// the answer has to be the one of the app, but for the one named exception. The same host names every route that takes a passkey: the
/// ones that give another app, a program or a device access are not among them. Nothing is started and no database is used.
/// </summary>
[TestFixture]
public class AppRulesBeforeProofGuardTests
{
    private const string Scheme = KcAuthOptions.DefaultSchemeName;
    private const int AppRefusal = StatusCodes.Status418ImATeapot;
    private const string JsonBody = "{}";

    // Asks for its fresh sign-in first on purpose; only an own proof, which counts once, runs behind the rules of the app.
    private const string TokenCreation = "POST api/mcp/tokens";

    private static readonly string[] AskedOnBothSides =
    [
        "POST api/devices/pairing-code", "POST api/llm/providers", "POST api/mcp-client/connections",
        TokenCreation, "POST api/session/password", "POST api/session/recovery-codes", "POST api/session/step-up",
        "POST api/session/totp", "POST api/session/totp/disable", "POST api/session/totp/enrolment",
        "POST api/speech/models/install", "POST api/speech/settings/cloud-consent",
        "PUT api/mcp-client/connections/{connectionId:guid}/endpoint", "PUT api/mcp-client/connections/{connectionId:guid}/token",
    ];

    private static readonly string[] AskedAtTheSource =
    [
        "DELETE api/app-link/clients/{clientId:guid}/masking", "POST api/app-link/clients/{clientId:guid}/masking", "POST api/app-link/clients/{clientId:guid}/shared-settings", "POST api/app-link/codes", "PUT api/app-link/clients/{clientId:guid}/sign-in",
    ];

    private static readonly string[] AskedAtTheLinkedApp =
    [
        "DELETE api/app-link/source", "POST api/app-link/source", "POST api/app-link/source/adopt", "POST api/app-link/source/apply",
        "POST api/app-link/source/confirm-host",
    ];

    // Demanded only where every action takes its own proof.
    private static readonly string[] AskedForTheOwnProof = ["POST api/session/events"];

    private static readonly string[] AskedForPasskeys =
    [
        "DELETE api/session/passkeys/{id:guid}", "POST api/session/passkeys", "POST api/session/passkeys/options", "POST api/session/passkeys/proof",
    ];

    private static readonly string[] TakingAPasskey =
    [
        "DELETE api/llm/models/{modelId}", "DELETE api/llm/providers/{providerId}", "POST api/llm/models/sync", "POST api/llm/providers",
        "POST api/llm/providers/{providerId}/models/sync", "PUT api/llm/models/{modelId}/default", "PUT api/llm/models/{modelId}/enabled",
        "PUT api/llm/tasks/{taskKey}", "POST api/llm/models",
        "POST api/speech/settings/cloud-consent", "PUT api/llm/providers/{providerId}", "PUT api/speech/settings",
    ];

    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public async Task The_rules_of_the_app_answer_before_the_proof_is_asked_for(bool linked, bool ownProof)
    {
        await using var app = Build(linked, ownProof);
        var asking = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>().Where(AsksForProof).ToList();

        asking.Select(KcRecoveryRestriction.RouteKey).ShouldBe(AskedOnBothSides.Concat(linked ? AskedAtTheLinkedApp : AskedAtTheSource).Concat(ownProof ? AskedForPasskeys.Concat(AskedForTheOwnProof) : []), ignoreOrder: true);
        var askedFirst = new List<string>();
        foreach (var endpoint in asking)
        {
            if (await AnswerAsync(app, endpoint) != AppRefusal)
            {
                askedFirst.Add(KcRecoveryRestriction.RouteKey(endpoint));
            }
        }

        askedFirst.ShouldBe([TokenCreation]);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Only_the_named_routes_take_a_passkey(bool linked)
    {
        await using var app = Build(linked, ownProof: true);
        string[] ofTheLink = linked
            ? ["POST api/app-link/source/adopt", "POST api/app-link/source/apply", "POST api/app-link/source/confirm-host"]
            : [];

        ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<KcPasskeyProofMetadata>() is not null)
            .Select(KcRecoveryRestriction.RouteKey).ShouldBe(TakingAPasskey.Concat(ofTheLink), ignoreOrder: true);
    }

    private static bool AsksForProof(Endpoint endpoint) =>
        endpoint.Metadata.GetMetadata<KcFreshSignInMetadata>() is not null
        || endpoint.Metadata.GetMetadata<KcProvenAtHouseMetadata>() is not null
        || endpoint.Metadata.GetMetadata<KcRefusedAtHouseMetadata>() is not null;

    private static async Task<int> AnswerAsync(WebApplication app, RouteEndpoint endpoint)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        http.SetEndpoint(endpoint);
        http.Features.Set(new OwnerSessionFeature(new ValidatedOwnerSession(Guid.NewGuid(), DateTime.UnixEpoch, OwnerAuthMethod.Linked, false)) { AtHouse = true });
        http.Request.Method = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods[0];
        http.Request.ContentType = "application/json";
        http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(JsonBody));
        http.Request.ContentLength = JsonBody.Length;
        foreach (var parameter in endpoint.RoutePattern.Parameters)
        {
            http.Request.RouteValues[parameter.Name] = Guid.NewGuid().ToString();
        }

        await endpoint.RequestDelegate!(http);
        return http.Response.StatusCode;
    }

    private static WebApplication Build(bool linked, bool ownProof)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddDbContext<FullTestDbContext>(options => options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        builder.Services.AddAuthorization();
        builder.Services.AddDataProtection();
        builder.Services.WithoutModelInstaller().AddCogiArtCommonLibrarySourcePorts();
        builder.Services.AddCogiArtCommonSignInSource<FullTestDbContext>();
        builder.Services.AddCogiArtCommon<FullTestDbContext>(options =>
        {
            options.Speech.LocalSttUrl = TestHost.TestSpeechServiceUrl;
            options.Llm.Enabled = true;
            options.Llm.SecretPurpose = TestHost.TestSecretPurpose;
            options.Auth.Enabled = true;
            KcAuthOptionsTests.Valid(options.Auth);
            options.Auth.OwnProofPerAction = ownProof;
            options.Auth.PasskeyOrigin = ownProof ? "http://localhost:5210" : null;
            options.Mcp.Enabled = true;
            KcMcpOptionsTests.Valid(options.Mcp);
            options.McpClient.Enabled = true;
            KcMcpClientOptionsTests.Valid(options.McpClient);
            options.Devices.Enabled = true;
            KcDevicesOptionsTests.Valid(options.Devices);
            options.Devices.Scopes = [KcDevicesOptionsTests.ValidScope];
            options.AboutMe.Recipients = [new KcAboutMeRecipient("other-app", "Other") { MaskKinds = [AboutMeKind.Street] }];
            options.AppLink.SourceEnabled = !linked;
            options.AppLink.LinkedEnabled = linked;
            AppLinkSourceHost.Valid(options.AppLink);
            options.AppLink.AppName = AppLinkLinkedHost.AppName;
        });
        var app = builder.Build();
        app.MapCogiArtCommonAuth((endpoint, _) => Refuse(endpoint));
        app.MapCogiArtCommonSpeech((endpoint, _) => Refuse(endpoint.RequireScheme(Scheme)));
        app.MapCogiArtCommonLlm((endpoint, _) => Refuse(endpoint.RequireScheme(Scheme)));
        app.MapCogiArtCommonMcp(Scheme, (endpoint, _) => Refuse(endpoint));
        app.MapCogiArtCommonMcpClient((endpoint, _) => Refuse(endpoint));
        app.MapCogiArtCommonDevices((endpoint, _) => Refuse(endpoint));
        if (linked)
        {
            app.MapCogiArtCommonAppLinkLinked(Scheme, KcAppLinkFreshSignIn.LibraryAuth, (endpoint, _) => Refuse(endpoint));
        }
        else
        {
            app.MapCogiArtCommonAppLinkSource(Scheme, KcAppLinkFreshSignIn.LibraryAuth, (endpoint, _) => Refuse(endpoint));
            app.MapCogiArtCommonSignInRight(Scheme, KcAppLinkFreshSignIn.LibraryAuth, (endpoint, _) => Refuse(endpoint));
        }

        return app;
    }

    private static void Refuse(IEndpointConventionBuilder endpoint) =>
        endpoint.AddEndpointFilter((_, _) => ValueTask.FromResult<object?>(Results.StatusCode(AppRefusal)));
}
