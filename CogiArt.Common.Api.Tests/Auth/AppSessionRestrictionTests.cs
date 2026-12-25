// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Auth;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>The recovery gate for the sessions of an app that keeps its own: what each answer of the app opens and refuses.</summary>
[TestFixture]
public class AppSessionRestrictionTests
{
    private const string Gated = "/gated";
    private const string Allowed = "/allowed";
    private const string Proven = "/proven";
    private const string ExceptEmergencyLink = "/except-emergency-link";

    [TestCase(KcSessionRestriction.None, true, true, true)]
    [TestCase(KcSessionRestriction.Recovery, false, true, true)]
    [TestCase(KcSessionRestriction.EmergencyLink, false, false, true)]
    [TestCase(KcSessionRestriction.Unknown, false, false, true)]
    [TestCase((KcSessionRestriction)99, false, false, true)]
    [TestCase(null, true, true, true)]
    public async Task The_gate_follows_what_the_app_says(KcSessionRestriction? says, bool gated, bool exceptEmergencyLink, bool allowed)
    {
        await using var app = await StartAsync(says);
        using var client = app.GetTestClient();

        (await PassesAsync(client, Gated)).ShouldBe(gated);
        (await PassesAsync(client, ExceptEmergencyLink)).ShouldBe(exceptEmergencyLink);
        (await PassesAsync(client, Allowed)).ShouldBe(allowed);
    }

    [TestCase(KcSessionRestriction.None, true)]
    [TestCase(KcSessionRestriction.Recovery, false)]
    [TestCase(KcSessionRestriction.EmergencyLink, false)]
    [TestCase(KcSessionRestriction.Unknown, false)]
    [TestCase(null, true)]
    public async Task A_restricted_session_of_the_app_gives_no_proof(KcSessionRestriction? says, bool passes)
    {
        await using var app = await StartAsync(says);
        using var client = app.GetTestClient();

        using var answer = await client.GetAsync(Proven);

        answer.StatusCode.ShouldBe(passes ? HttpStatusCode.OK : HttpStatusCode.Forbidden);
        answer.Headers.Contains(KcFreshSignIn.HeaderName).ShouldBe(!passes);
        if (!passes)
        {
            answer.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.NotFromHereValue]);
        }
    }

    private static async Task<bool> PassesAsync(HttpClient client, string path)
    {
        using var answer = await client.GetAsync(path);
        if (answer.StatusCode == HttpStatusCode.Forbidden)
        {
            answer.Headers.GetValues(KcRecoveryRestriction.HeaderName).ShouldBe([KcRecoveryRestriction.HeaderValue]);
            return false;
        }

        answer.StatusCode.ShouldBe(HttpStatusCode.OK);
        return true;
    }

    private static async Task<WebApplication> StartAsync(KcSessionRestriction? says)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        if (says is { } restriction)
        {
            builder.Services.AddSingleton<IAppSessionRestriction>(new FixedAppSessionRestriction(restriction));
        }

        var app = builder.Build();
        app.MapGet(Gated, () => Results.Ok()).RequireUnrestrictedOwnerSession();
        app.MapGet(Allowed, () => Results.Ok()).RequireUnrestrictedOwnerSession().AllowRecoveryRestrictedSession();
        app.MapGet(ExceptEmergencyLink, () => Results.Ok()).RequireUnrestrictedOwnerSession().AllowRecoveryRestrictedSessionExceptEmergencyLink();
        app.MapGet(Proven, () => Results.Ok()).ProvenAtHouse();
        await app.StartAsync();
        return app;
    }
}
