// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.Preferences;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// Every owner route of the library (preferences, speech, LLM, MCP, session) carries the recovery gate, and exactly the routes below let a
/// session opened with a recovery code through, each with its reason and its source in the reference app's allow-list (owner decision
/// 2026-12-18, a2; the authenticator set-up is refused until the owner decides, fail safe). A new owner route is refused to such a session until it is listed here; a listed route that is gone, anonymous or
/// refused fails the second test. The routes are read from an application that maps every area and is built but never started.
/// </summary>
[TestFixture]
public class RecoveryRestrictionRouteGuardTests
{
    private const string Read = "reading: the reference app leaves every read open to a restricted session (read and work)";
    private const string NormalWork = "normal work the reference app keeps open (its list: NormalWork)";
    private const string Additive = "adds something new; it stays until deleted, which needs an unrestricted session (its list: Additive)";
    private const string DisplayPreference = "a display choice of the owner (its list: DisplayPreference)";
    private const string OpenPoint = "on the reference app's list as an open point of its owner (PUT api/speech/settings)";
    private const string StepUp = "confirms the own session only; the session stays restricted (its list: StepUp)";

    private static readonly Dictionary<string, string> AllowList = new(StringComparer.Ordinal)
    {
        ["GET api/preferences"] = Read,
        ["PUT api/preferences/theme"] = DisplayPreference,
        ["PUT api/preferences/language"] = DisplayPreference,
        ["GET api/speech/settings"] = Read,
        ["PUT api/speech/settings"] = OpenPoint,
        ["POST api/speech/transcribe"] = NormalWork,
        ["GET api/speech/status"] = Read,
        ["GET api/speech/glossary"] = Read,
        ["POST api/speech/glossary"] = Additive,
        ["POST api/speech/synthesize"] = NormalWork,
        ["GET api/speech/voice"] = Read,
        ["PUT api/speech/voice/spoken-replies"] = DisplayPreference,
        ["GET api/llm/providers"] = Read,
        ["POST api/llm/providers/discover"] = NormalWork,
        ["GET api/llm/administration"] = Read,
        ["GET api/llm/usage/today"] = Read,
        ["GET api/llm/models"] = Read,
        ["POST api/llm/models"] = Additive,
        ["POST api/llm/models/sync"] = Additive,
        ["POST api/llm/providers/{providerId}/models/sync"] = Additive,
        ["GET api/llm/models/sync-log"] = Read,
        ["GET api/llm/tasks"] = Read,
        ["GET api/mcp/settings"] = Read,
        ["GET api/mcp/tokens"] = Read,
        ["GET api/session/events/reset"] = Read,
        ["POST api/session/events"] = Read,
        ["GET api/session/second-factor"] = Read,
        ["POST api/session/step-up"] = StepUp,
    };

    private static readonly string[] Refused =
    [
        "POST api/session/password",
        "POST api/session/totp/enrolment",
        "POST api/session/totp",
        "POST api/session/totp/disable",
        "POST api/session/recovery-codes",
        "POST api/speech/settings/cloud-consent",
        "POST api/speech/models/install",
            "DELETE api/speech/settings/cloud-consent",
        "POST api/mcp/tokens",
        "DELETE api/mcp/tokens/{tokenId:guid}",
        "POST api/llm/providers",
        "PUT api/llm/providers/{providerId}",
        "DELETE api/llm/providers/{providerId}",
        "PUT api/llm/models/{modelId}/enabled",
        "DELETE api/llm/models/{modelId}",
        "PUT api/llm/models/{modelId}/default",
        "PUT api/llm/tasks/{taskKey}",
        "PUT api/speech/glossary/{id:guid}",
        "DELETE api/speech/glossary/{id:guid}",
    ];

    [Test]
    public void Every_owner_route_carries_the_recovery_gate()
    {
        using var app = BuildApp();

        KcRecoveryRestriction.Ungated(Endpoints(app), KcAuthOptions.DefaultSchemeName).ShouldBeEmpty();
    }

    [Test]
    public void Every_writing_route_states_its_kind()
    {
        using var app = BuildApp();

        KcWriteKinds.Unclassified(Endpoints(app)).ShouldBeEmpty();
    }

    [Test]
    public void Exactly_the_listed_routes_let_a_restricted_session_through()
    {
        using var app = BuildApp();
        var owner = Endpoints(app).Where(endpoint => endpoint.Metadata.GetMetadata<KcRecoveryGateMetadata>() is not null).ToList();

        var allowed = owner.Where(endpoint => endpoint.Metadata.GetMetadata<KcRecoveryAllowedMetadata>() is not null).Select(Key).ToList();
        var refused = owner.Where(endpoint => endpoint.Metadata.GetMetadata<KcRecoveryAllowedMetadata>() is null).Select(Key).ToList();

        allowed.ShouldBe(AllowList.Keys, ignoreOrder: true);
        refused.ShouldBe(Refused, ignoreOrder: true);
        AllowList.Values.ShouldAllBe(reason => !string.IsNullOrWhiteSpace(reason));
    }

    [Test]
    public void An_owner_route_without_the_gate_is_reported()
    {
        using var app = BuildApp(extra: routes => routes.MapPost("api/app/own", () => Results.NoContent()).RequireScheme(KcAuthOptions.DefaultSchemeName));

        KcRecoveryRestriction.Ungated(Endpoints(app), KcAuthOptions.DefaultSchemeName).ShouldBe(["POST api/app/own"]);
    }

    [Test]
    public void A_gated_group_with_an_allowed_route_is_not_reported()
    {
        using var app = BuildApp(extra: routes =>
        {
            var group = routes.MapGroup("api/app").RequireScheme(KcAuthOptions.DefaultSchemeName).RequireUnrestrictedOwnerSession();
            group.MapDelete("own", () => Results.NoContent());
            group.MapGet("own", () => Results.NoContent()).AllowRecoveryRestrictedSession();
        });

        KcRecoveryRestriction.Ungated(Endpoints(app), KcAuthOptions.DefaultSchemeName).ShouldBeEmpty();
    }

    private static WebApplication BuildApp(Action<IEndpointRouteBuilder>? extra = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddDbContext<AuthTestDbContext>(options => options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        builder.Services.AddAuthorization();
        builder.Services.AddDataProtection();
        builder.Services.AddCogiArtCommon<AuthTestDbContext>(options =>
        {
            options.Speech.LocalSttUrl = TestHost.TestSpeechServiceUrl;
            options.Llm.Enabled = true;
            options.Llm.SecretPurpose = TestHost.TestSecretPurpose;
            options.Mcp.Enabled = true;
            KcMcpOptionsTests.Valid(options.Mcp);
            options.Auth.Enabled = true;
            KcAuthOptionsTests.Valid(options.Auth);
        });
        var app = builder.Build();
        app.MapCogiArtCommonAuth();
        app.MapCogiArtCommonPreferences((endpoint, _) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName));
        app.MapCogiArtCommonSpeech((endpoint, _) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName));
        app.MapCogiArtCommonLlm((endpoint, _) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName));
        app.MapCogiArtCommonMcp(KcAuthOptions.DefaultSchemeName);
        extra?.Invoke(app);
        return app;
    }

    private static List<Endpoint> Endpoints(WebApplication app) =>
        ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).ToList();

    private static string Key(Endpoint endpoint) => KcRecoveryRestriction.RouteKey(endpoint);
}
