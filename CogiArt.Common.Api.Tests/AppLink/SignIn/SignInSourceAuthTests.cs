// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Source;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>A source that signs its owner in with the library's Auth area, through the default sessions adapter.</summary>
[TestFixture]
[Category("Integration")]
public sealed class SignInSourceAuthTests
{
    private ManualTimeProvider _time = null!;
    private AuthTestHost _host = null!;
    private SignInTestLink _link = null!;
    private string _cookie = string.Empty;
    private Func<Task>? _beforeGiving;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _beforeGiving = null;
        _time = new ManualTimeProvider(DateTimeOffset.UtcNow);
        _host = await AuthTestHost.StartAsync<SignInAuthSourceTestDbContext>(
            time: _time,
            common: options =>
            {
                options.AppLink.SourceEnabled = true;
                AppLinkSourceHost.Valid(options.AppLink);
            },
            services: services =>
            {
                services.AddSingleton<ISharedAiProviderReader>(new FakeSharedProviders());
                services.AddSingleton<IAppLinkEvents>(new FakeAppLinkEvents());
                services.AddScoped(provider => new SignInSourceTestDbContextAccessor(provider.GetRequiredService<SignInAuthSourceTestDbContext>()));
                services.AddCogiArtCommonSignInSource<SignInAuthSourceTestDbContext>();
            },
            map: app =>
            {
                app.MapCogiArtCommonAppLinkSource(KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, (_, _) => { });
                app.MapCogiArtCommonSignInSource((_, _) => { });
                app.MapCogiArtCommonSignInRight(KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, RunsStepBeforeGiving);
            });
        _cookie = await _host.SetUpOwnerAsync();
        _link = await SignInTestLink.CreateAsync(_host.App);
    }

    [TearDown]
    public async Task TearDown() => await _host.DisposeAsync();

    [Test]
    public async Task The_owner_cookie_approves_and_sign_off_ends_that_owner_session()
    {
        var (attempt, reference) = await CollectedAsync();

        (await _link.StatusAsync(attempt, reference, used: true)).Kind.ShouldBe(SignInResultKind.Alive);
        (await _link.SignOffAsync(attempt, reference)).Kind.ShouldBe(SignInResultKind.Ended);

        using var after = await _host.GetAsync("/api/session/events/reset", _cookie);
        after.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task The_number_of_the_credentials_travels_on_wish_only_also_with_ended_and_revoked()
    {
        var before = await CredentialVersionAsync();
        (await _link.StatusAsync(Guid.NewGuid())).CredentialVersion.ShouldBeNull();
        (await _link.StatusAsync(Guid.NewGuid(), wantsCredentialVersion: true)).CredentialVersion.ShouldBe(before);

        using var changed = await _host.PostAsync(
            "/api/session/password", new { currentPassword = AuthTestHost.Password, newPassword = "another long password" }, _cookie);
        changed.IsSuccessStatusCode.ShouldBeTrue(changed.StatusCode.ToString());

        (await _link.StatusAsync(Guid.NewGuid(), wantsCredentialVersion: true)).CredentialVersion.ShouldBe(before + 1);
        var ended = await _link.StatusAsync(Guid.NewGuid(), SignInSessionReference.Create(), wantsCredentialVersion: true);
        ended.Kind.ShouldBe(SignInResultKind.Ended);
        ended.CredentialVersion.ShouldBe(before + 1);
        await using (var scope = _host.App.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<SignInAuthSourceTestDbContext>().Set<AppLinkClient>()
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.State, AppLinkClientState.Revoked));
        }

        var revoked = await _link.StatusAsync(Guid.NewGuid(), wantsCredentialVersion: true);
        revoked.Kind.ShouldBe(SignInResultKind.Revoked);
        revoked.CredentialVersion.ShouldBe(before + 1);
    }

    private async Task<long> CredentialVersionAsync()
    {
        await using var scope = _host.App.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<SignInAuthSourceTestDbContext>().Set<OwnerAccount>()
            .AsNoTracking().SingleAsync()).CredentialVersion;
    }

    [Test]
    public async Task A_session_idle_too_long_is_ended_for_the_linked_app()
    {
        var (attempt, reference) = await CollectedAsync();
        _time.Advance(TimeSpan.FromHours(OwnerSessionDefaults.IdleHours));

        (await _link.StatusAsync(attempt, reference)).Kind.ShouldBe(SignInResultKind.Ended);
    }

    [TestCase(false, SignInResultKind.Ended)]
    [TestCase(true, SignInResultKind.Alive)]
    public async Task An_emergency_session_gives_a_restricted_yes_only_to_an_app_that_can_hold_it(bool accepts, SignInResultKind expected)
    {
        await using (var scope = _host.App.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<SignInAuthSourceTestDbContext>().Set<OwnerSession>()
                .ExecuteUpdateAsync(set => set.SetProperty(session => session.RecoveryRestricted, true));
        }

        var verifier = SignInVerifier.Create();
        var attempt = Guid.NewGuid();
        var request = SignInRequest.Create(_link.Id, attempt, verifier, SignInKind.Open).Format();
        using var response = await _host.PostAsync(SignInRoutes.Approve, new { request, way = "browser" }, _cookie);
        var approved = (await response.Content.ReadFromJsonAsync<SignInApproveAnswer>())!;

        var result = await _link.CollectAsync(attempt, verifier, approved.Release!, acceptsRestricted: accepts);

        result.Kind.ShouldBe(expected);
        result.Restricted.ShouldBe(accepts);
    }

    [Test]
    public async Task A_restricted_yes_ends_with_the_next_normal_sign_in_at_the_source()
    {
        await using (var scope = _host.App.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<SignInAuthSourceTestDbContext>().Set<OwnerSession>()
                .ExecuteUpdateAsync(set => set.SetProperty(session => session.RecoveryRestricted, true));
        }

        var verifier = SignInVerifier.Create();
        var attempt = Guid.NewGuid();
        var request = SignInRequest.Create(_link.Id, attempt, verifier, SignInKind.Open).Format();
        using var response = await _host.PostAsync(SignInRoutes.Approve, new { request, way = "browser" }, _cookie);
        var approved = (await response.Content.ReadFromJsonAsync<SignInApproveAnswer>())!;
        var reference = (await _link.CollectAsync(attempt, verifier, approved.Release!, acceptsRestricted: true)).SessionReference!;
        (await _link.StatusAsync(attempt, reference)).Kind.ShouldBe(SignInResultKind.Alive);

        _time.Advance(TimeSpan.FromMinutes(1));
        using var login = await _host.PostAsync("/" + AuthRoutes.Login, new { password = AuthTestHost.Password });
        login.IsSuccessStatusCode.ShouldBeTrue();

        (await _link.StatusAsync(attempt, reference)).Kind.ShouldBe(SignInResultKind.Ended);
    }

    [Test]
    public async Task An_emergency_session_older_than_a_normal_sign_in_cannot_say_yes_again()
    {
        await using (var scope = _host.App.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<SignInAuthSourceTestDbContext>().Set<OwnerSession>()
                .ExecuteUpdateAsync(set => set.SetProperty(session => session.RecoveryRestricted, true));
        }

        _time.Advance(TimeSpan.FromMinutes(1));
        using var secondBrowser = await _host.PostAsync("/" + AuthRoutes.Login, new { password = AuthTestHost.Password });
        secondBrowser.IsSuccessStatusCode.ShouldBeTrue();

        var verifier = SignInVerifier.Create();
        var request = SignInRequest.Create(_link.Id, Guid.NewGuid(), verifier, SignInKind.Open).Format();
        using var response = await _host.PostAsync(SignInRoutes.Approve, new { request, way = "browser" }, _cookie);
        var approved = (await response.Content.ReadFromJsonAsync<SignInApproveAnswer>())!;

        approved.Status.ShouldNotBe(SignInApproveStatuses.Done);
    }

    [Test]
    public async Task Sign_out_everywhere_ends_all_sessions_and_is_reported_to_the_linked_app()
    {
        var (attempt, reference) = await CollectedAsync();
        await SignOutEverywhereAsync();

        _time.Advance(TimeSpan.FromMinutes(1));
        var status = await _link.StatusAsync(attempt, reference);

        status.Kind.ShouldBe(SignInResultKind.Ended);
        status.SinceSignOutEverywhere.ShouldNotBeNull().ShouldBe(TimeSpan.FromMinutes(1), TimeSpan.FromSeconds(1));
        using var after = await _host.GetAsync("/api/session/events/reset", _cookie);
        after.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Giving_and_taking_the_right_changes_this_one_entry_only()
    {
        await SetSectionsAsync("ai-providers,other");

        (await RightAsync(HttpMethod.Put)).ShouldBe(HttpStatusCode.NoContent);
        (await RightAsync(HttpMethod.Put)).ShouldBe(HttpStatusCode.NoContent);
        (await SectionsAsync()).ShouldBe("ai-providers,other,sign-in");
        (await AllowedAsync()).ShouldBeTrue();
        (await _link.StatusAsync(Guid.NewGuid())).Kind.ShouldBe(SignInResultKind.Alive);

        (await RightAsync(HttpMethod.Delete)).ShouldBe(HttpStatusCode.NoContent);
        (await SectionsAsync()).ShouldBe("ai-providers,other");
        (await AllowedAsync()).ShouldBeFalse();
        (await _link.StatusAsync(Guid.NewGuid())).Kind.ShouldBe(SignInResultKind.Ended);
    }

    [Test]
    public async Task Only_a_fresh_sign_in_gives_the_right_but_an_older_one_takes_it_away()
    {
        await SetSectionsAsync("ai-providers");
        _time.Advance(TimeSpan.FromHours(1));

        (await RightAsync(HttpMethod.Put)).ShouldBe(HttpStatusCode.Forbidden);
        (await SectionsAsync()).ShouldBe("ai-providers");
        await SetSectionsAsync("ai-providers,sign-in");
        (await RightAsync(HttpMethod.Delete)).ShouldBe(HttpStatusCode.NoContent);
        (await SectionsAsync()).ShouldBe("ai-providers");
    }

    [Test]
    public async Task The_right_is_not_given_when_the_session_ends_after_the_request_was_let_in()
    {
        await SetSectionsAsync("ai-providers");
        _beforeGiving = SignOutEverywhereAsync;

        (await RightAsync(HttpMethod.Put)).ShouldBe(HttpStatusCode.Unauthorized);

        (await SectionsAsync()).ShouldBe("ai-providers");
    }

    [Test]
    public async Task The_right_is_not_given_when_only_the_number_moves_and_the_next_try_works()
    {
        await SetSectionsAsync("ai-providers");

        using var refused = await OwnerRowLock.SendWhileHeldAsync(
            () => _host.SendAsync(HttpMethod.Put, RightRoute(_link.Id), cookie: _cookie), OwnerCredentials.RaiseAsync);

        (await SectionsAsync()).ShouldBe("ai-providers");
        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await refused.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("access-data-moved");

        (await RightAsync(HttpMethod.Put)).ShouldBe(HttpStatusCode.NoContent);
        (await SectionsAsync()).ShouldBe("ai-providers,sign-in");
    }

    [Test]
    public async Task An_emergency_session_can_neither_give_nor_take_the_right()
    {
        await SetSectionsAsync("ai-providers");
        await using (var scope = _host.App.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<SignInAuthSourceTestDbContext>().Set<OwnerSession>()
                .ExecuteUpdateAsync(set => set.SetProperty(session => session.RecoveryRestricted, true));
        }

        (await RightAsync(HttpMethod.Put)).ShouldBe(HttpStatusCode.Forbidden);
        (await RightAsync(HttpMethod.Delete)).ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task The_right_routes_need_the_owner_and_a_living_link()
    {
        using var anonymous = await _host.SendAsync(HttpMethod.Put, RightRoute(_link.Id));
        using var unknown = await _host.SendAsync(HttpMethod.Put, RightRoute(Guid.NewGuid()), cookie: _cookie);
        await using (var scope = _host.App.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<SignInAuthSourceTestDbContext>().Set<AppLinkClient>()
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.State, AppLinkClientState.Revoked));
        }

        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RightAsync(HttpMethod.Put)).ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Taking_the_right_away_ends_every_yes_of_the_link_but_not_the_owner_session()
    {
        var (attempt, reference) = await CollectedAsync();
        var open = Guid.NewGuid();
        var verifier = SignInVerifier.Create();
        var request = SignInRequest.Create(_link.Id, open, verifier, SignInKind.Open).Format();
        using var response = await _host.PostAsync(SignInRoutes.Approve, new { request, way = "browser" }, _cookie);
        var release = (await response.Content.ReadFromJsonAsync<SignInApproveAnswer>())!.Release!;

        (await RightAsync(HttpMethod.Delete)).ShouldBe(HttpStatusCode.NoContent);
        (await RightAsync(HttpMethod.Put)).ShouldBe(HttpStatusCode.NoContent);

        (await _link.StatusAsync(attempt, reference)).Kind.ShouldBe(SignInResultKind.Ended);
        (await _link.CollectAsync(open, verifier, release)).Kind.ShouldBe(SignInResultKind.Ended);
        using var owner = await _host.GetAsync("/api/session/events/reset", _cookie);
        owner.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_stored_sign_out_mark_from_the_future_is_moved_to_now_once()
    {
        var future = _time.GetUtcNow().UtcDateTime.AddHours(5);
        await using (var scope = _host.App.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<SignInAuthSourceTestDbContext>();
            context.Add(new SignInSignOutMark { Id = SignInSignOutMark.SingleId, OccurredUtc = future });
            await context.SaveChangesAsync();
        }

        (await _link.StatusAsync(Guid.NewGuid())).SinceSignOutEverywhere.ShouldBe(TimeSpan.Zero);
        _time.Advance(TimeSpan.FromSeconds(90));

        (await _link.StatusAsync(Guid.NewGuid())).SinceSignOutEverywhere.ShouldNotBeNull()
            .ShouldBe(TimeSpan.FromSeconds(90), TimeSpan.FromSeconds(1));
    }

    [Test]
    public async Task The_client_list_says_that_sign_in_is_offered()
    {
        using var response = await _host.GetAsync("/" + AppLinkRoutes.Clients, _cookie);

        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("offersSignIn").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task Removing_the_shared_settings_keeps_the_sign_in_right_and_its_yes()
    {
        await SetSectionsAsync("ai-providers,profile,sign-in");
        var (attempt, reference) = await CollectedAsync();

        using var response = await _host.SendAsync(
            HttpMethod.Delete, "/" + AppLinkRoutes.ClientSharedSettings.Replace("{clientId:guid}", _link.Id.ToString()),
            cookie: _cookie);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SectionsAsync()).ShouldBe("ai-providers,sign-in");
        (await _link.StatusAsync(attempt, reference)).Kind.ShouldBe(SignInResultKind.Alive);
    }

    [Test]
    public async Task Taking_the_right_away_keeps_the_shared_settings()
    {
        await SetSectionsAsync("ai-providers,profile,sign-in");

        (await RightAsync(HttpMethod.Delete)).ShouldBe(HttpStatusCode.NoContent);

        (await SectionsAsync()).ShouldBe("ai-providers,profile");
    }

    [Test]
    public async Task A_right_given_to_a_new_code_holds_after_the_exchange()
    {
        using var created = await _host.PostAsync("/" + AppLinkRoutes.Codes, new { sections = new[] { "ai-providers" } }, _cookie);
        var answer = await created.Content.ReadFromJsonAsync<JsonElement>();
        var id = answer.GetProperty("id").GetGuid();
        using var given = await _host.SendAsync(HttpMethod.Put, RightRoute(id), cookie: _cookie);
        given.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var (request, keyPair) = LinkedAppProbe.Request(AppLinkCode.Parse(answer.GetProperty("code").GetString()!)!);
        keyPair.Dispose();
        using var exchanged = await _host.App.GetTestClient().PostAsJsonAsync("/" + AppLinkRoutes.Exchange, request);
        using var read = await _host.GetAsync(RightRoute(id), _cookie);

        exchanged.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await read.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("allowed").GetBoolean().ShouldBeTrue();
    }

    private static string RightRoute(Guid linkId) => $"/api/app-link/clients/{linkId}/sign-in";

    private void RunsStepBeforeGiving(RouteHandlerBuilder endpoint, KcEndpointKind kind)
    {
        if (kind != KcEndpointKind.SecretWrite)
        {
            return;
        }

        endpoint.AddEndpointFilter(async (context, next) =>
        {
            if (_beforeGiving is { } step)
            {
                _beforeGiving = null;
                await step();
            }

            return await next(context);
        });
    }

    private async Task SignOutEverywhereAsync()
    {
        await using var scope = _host.App.Services.CreateAsyncScope();
        var sessions = (KcOwnerSignInSessions<SignInAuthSourceTestDbContext>)scope.ServiceProvider.GetRequiredService<ISignInSourceSessions>();
        await sessions.SignOutEverywhereAsync(CancellationToken.None);
    }

    private async Task<HttpStatusCode> RightAsync(HttpMethod method)
    {
        using var response = await _host.SendAsync(method, RightRoute(_link.Id), cookie: _cookie);
        return response.StatusCode;
    }

    private async Task<bool> AllowedAsync()
    {
        using var response = await _host.GetAsync(RightRoute(_link.Id), _cookie);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("allowed").GetBoolean();
    }

    private async Task SetSectionsAsync(string sections)
    {
        await using var scope = _host.App.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SignInAuthSourceTestDbContext>().Set<AppLinkClient>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.AllowedSections, sections));
    }

    private async Task<string> SectionsAsync()
    {
        await using var scope = _host.App.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<SignInAuthSourceTestDbContext>().Set<AppLinkClient>()
            .AsNoTracking().SingleAsync()).AllowedSections;
    }

    private async Task<(Guid Attempt, string Reference)> CollectedAsync()
    {
        var attempt = Guid.NewGuid();
        var verifier = SignInVerifier.Create();
        var request = SignInRequest.Create(_link.Id, attempt, verifier, SignInKind.Open).Format();
        using var response = await _host.PostAsync(SignInRoutes.Approve, new { request, way = "browser" }, _cookie);
        var approved = (await response.Content.ReadFromJsonAsync<SignInApproveAnswer>())!;
        approved.Status.ShouldBe(SignInApproveStatuses.Done);
        var result = await _link.CollectAsync(attempt, verifier, approved.Release!);
        result.Kind.ShouldBe(SignInResultKind.Alive);
        return (attempt, result.SessionReference!);
    }
}
