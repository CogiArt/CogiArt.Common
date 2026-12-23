// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;
using System.Net;
using System.Net.Http.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Source;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.DataProtection;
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

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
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
            map: app => app.MapCogiArtCommonSignInSource((_, _) => { }));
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

        using var after = await _host.GetAsync("/api/session/events", _cookie);
        after.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_session_idle_too_long_is_ended_for_the_linked_app()
    {
        var (attempt, reference) = await CollectedAsync();
        _time.Advance(TimeSpan.FromHours(OwnerSessionDefaults.IdleHours));

        (await _link.StatusAsync(attempt, reference)).Kind.ShouldBe(SignInResultKind.Ended);
    }

    [Test]
    public async Task An_emergency_session_gives_no_yes()
    {
        await using (var scope = _host.App.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<SignInAuthSourceTestDbContext>().Set<OwnerSession>()
                .ExecuteUpdateAsync(set => set.SetProperty(session => session.RecoveryRestricted, true));
        }

        var request = SignInRequest.Create(_link.Id, Guid.NewGuid(), SignInVerifier.Create(), SignInKind.Open).Format();
        using var response = await _host.PostAsync(SignInRoutes.Approve, new { request }, _cookie);

        (await response.Content.ReadFromJsonAsync<SignInApproveAnswer>())!.Status.ShouldBe(SignInApproveStatuses.Refused);
    }

    [Test]
    public async Task Sign_out_everywhere_ends_all_sessions_and_is_reported_to_the_linked_app()
    {
        var (attempt, reference) = await CollectedAsync();
        await using (var scope = _host.App.Services.CreateAsyncScope())
        {
            var sessions = (KcOwnerSignInSessions<SignInAuthSourceTestDbContext>)scope.ServiceProvider.GetRequiredService<ISignInSourceSessions>();
            await sessions.SignOutEverywhereAsync(CancellationToken.None);
        }

        _time.Advance(TimeSpan.FromMinutes(1));
        var status = await _link.StatusAsync(attempt, reference);

        status.Kind.ShouldBe(SignInResultKind.Ended);
        status.SinceSignOutEverywhere.ShouldNotBeNull().ShouldBe(TimeSpan.FromMinutes(1), TimeSpan.FromSeconds(1));
        using var after = await _host.GetAsync("/api/session/events", _cookie);
        after.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private async Task<(Guid Attempt, string Reference)> CollectedAsync()
    {
        var attempt = Guid.NewGuid();
        var verifier = SignInVerifier.Create();
        var request = SignInRequest.Create(_link.Id, attempt, verifier, SignInKind.Open).Format();
        using var response = await _host.PostAsync(SignInRoutes.Approve, new { request }, _cookie);
        var approved = (await response.Content.ReadFromJsonAsync<SignInApproveAnswer>())!;
        approved.Status.ShouldBe(SignInApproveStatuses.Done);
        var result = await _link.CollectAsync(attempt, verifier, approved.Release!);
        result.Kind.ShouldBe(SignInResultKind.Alive);
        return (attempt, result.SessionReference!);
    }
}
