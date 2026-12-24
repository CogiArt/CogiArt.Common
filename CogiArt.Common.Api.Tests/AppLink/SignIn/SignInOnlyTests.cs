// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Source;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Net.Http.Headers;
using NUnit.Framework;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>The sign-in-only side against a real source: what it opens, what the source can end and what it cannot.</summary>
[TestFixture]
[Category("Integration")]
public sealed class SignInOnlyTests
{
    private const string SourceSession = "source-session";

    // The shared test database has the key to the library's sessions; an app of this role has no such key.
    private const string DropSessionKey =
        "ALTER TABLE app_sign_in_session DROP CONSTRAINT fk_app_sign_in_session_owner_session_session_id";

    private const string RestoreSessionKey =
        "TRUNCATE app_sign_in_session; ALTER TABLE app_sign_in_session ADD CONSTRAINT " +
        "fk_app_sign_in_session_owner_session_session_id FOREIGN KEY (session_id) REFERENCES owner_session (id) ON DELETE CASCADE";

    private ManualTimeProvider _time = null!;
    private FakeSignInSessions _source = null!;
    private FakeAppSessions _app = null!;
    private WebApplication _sourceHost = null!;
    private SwitchableSourceHandler _wire = null!;
    private AuthTestHost _linked = null!;
    private SignInTestLink _link = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(DateTimeOffset.UtcNow);
        _source = new FakeSignInSessions();
        _source.Living[SourceSession] = new SignInSourceSession(SourceSession, false, Now() + TimeSpan.FromDays(6));
        _app = new FakeAppSessions { Now = Now() };
        _sourceHost = await AppLinkSourceHost.StartAsync(
            new FakeSharedProviders(), new LogCapture(), _time,
            services: services =>
            {
                services.AddDbContext<SignInSourceTestDbContext>(options =>
                    options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
                services.AddSingleton<ISignInSourceSessions>(_source);
                services.AddScoped(provider =>
                    new SignInSourceTestDbContextAccessor(provider.GetRequiredService<SignInSourceTestDbContext>()));
                services.AddCogiArtCommonSignInSource<SignInSourceTestDbContext>();
            },
            map: app => app.MapCogiArtCommonSignInSource((_, _) => { }));
        _link = await SignInTestLink.CreateAsync(_sourceHost);
        _wire = new SwitchableSourceHandler(_sourceHost.GetTestServer().CreateHandler());
        _linked = await StartLinkedAsync(_app);
        await WithLinkedAsync((context, _) => context.Database.ExecuteSqlRawAsync(DropSessionKey));
        await ConnectAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await WithLinkedAsync((context, _) => context.Database.ExecuteSqlRawAsync(RestoreSessionKey));
        await _linked.DisposeAsync();
        await _sourceHost.DisposeAsync();
        _wire.Dispose();
    }

    [Test]
    public async Task A_yes_of_the_source_opens_a_derived_session_in_the_apps_own_store()
    {
        var derived = await SignInAsync();

        derived.Derived.ShouldBeTrue();
        derived.EndsUtc.ShouldBeLessThanOrEqualTo(Now() + TimeSpan.FromDays(6));
    }

    [Test]
    public async Task A_link_revoked_at_the_source_ends_derived_sessions_only_and_nothing_starts_again()
    {
        var own = await _app.OpenOwnAsync();
        var derived = await SignInAsync();
        await WithSourceAsync(context => context.Set<AppLinkClient>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.State, AppLinkClientState.Revoked)));
        _time.Advance(SignInLimits.StatusInterval);

        (await HoldsAsync(own, isDerived: false)).ShouldBeTrue();

        (await _app.IsActiveAsync(derived.Id)).ShouldBeFalse();
        (await _app.IsActiveAsync(own)).ShouldBeTrue();
        using var start = await _linked.PostAsync(SignInRoutes.Start);
        start.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Signing_out_everywhere_at_the_source_ends_own_sessions_once_however_often_it_is_heard()
    {
        await SignInAsync();
        var own = await _app.OpenOwnAsync();
        _time.Advance(TimeSpan.FromMinutes(5));
        _source.SignedOutEverywhereUtc = Now();

        for (var round = 0; round < 4; round++)
        {
            _time.Advance(SignInLimits.StatusInterval);
            await HoldsAsync(Guid.NewGuid(), isDerived: false);
        }

        (await _app.IsActiveAsync(own)).ShouldBeFalse();
        _app.OwnEnds.Count.ShouldBe(1);
    }

    [Test]
    public async Task Disconnecting_needs_no_source_and_leaves_own_sessions()
    {
        var own = await _app.OpenOwnAsync();
        var derived = await SignInAsync();
        await _sourceHost.StopAsync();
        _app.Now = Now().AddSeconds(1);

        await using (var scope = _linked.App.Services.CreateAsyncScope())
        {
            (await scope.ServiceProvider.GetRequiredService<SignInOnlyLink>().DisconnectAsync(CancellationToken.None)).ShouldBeTrue();
        }

        (await _app.IsActiveAsync(derived.Id)).ShouldBeFalse();
        (await _app.IsActiveAsync(own)).ShouldBeTrue();
        using var start = await _linked.PostAsync(SignInRoutes.Start);
        start.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task The_role_neither_counts_as_connected_nor_guards_the_librarys_sessions()
    {
        await using var scope = _linked.App.Services.CreateAsyncScope();

        scope.ServiceProvider.GetService<IAppLinkUpstreamState>().ShouldBeNull();
        scope.ServiceProvider.GetServices<IOwnerSessionGate>().ShouldBeEmpty();
    }

    [Test]
    public async Task Without_the_apps_sessions_the_app_does_not_start()
    {
        var failure = await Should.ThrowAsync<AggregateException>(() => StartLinkedAsync(app: null));

        failure.ToString().ShouldContain(nameof(ISignInAppSessions));
    }

    private Task<AuthTestHost> StartLinkedAsync(FakeAppSessions? app) =>
        AuthTestHost.StartAsync<SignInOnlyTestDbContext>(
            time: _time,
            common: options =>
            {
                options.AppLink.SignInOnlyEnabled = true;
                options.AppLink.SecretPurpose = "tests.app-link.v1";
            },
            services: services =>
            {
                if (app is not null)
                {
                    services.AddSingleton<ISignInAppSessions>(app);
                }

                services.PostConfigure<HttpClientFactoryOptions>(AppLinkHttpClientNames.Source, options =>
                {
                    options.HandlerLifetime = Timeout.InfiniteTimeSpan;
                    options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = _wire);
                });
            },
            map: host => host.MapCogiArtCommonSignInOnly((_, _) => { }));

    private Task ConnectAsync() =>
        WithLinkedAsync(async (context, services) =>
        {
            var protector = services.GetRequiredService<AppLinkSecretProtector>();
            context.Add(new AppLinkSource
            {
                Id = AppLinkSource.SingleId,
                LinkId = _link.Id,
                SourceAddress = AppLinkSourceHost.SourceAddress,
                SourceName = "Example Source",
                ProtectedToken = protector.Protect(Encoding.UTF8.GetBytes(_link.Token)),
                ProtectedLinkKey = protector.Protect(_link.Key),
                State = AppLinkLinkState.Active,
            });
            await context.SaveChangesAsync();
        });

    private async Task<FakeAppSession> SignInAsync()
    {
        using var started = await _linked.PostAsync(SignInRoutes.Start);
        started.StatusCode.ShouldBe(HttpStatusCode.OK);
        var start = (await started.Content.ReadFromJsonAsync<SignInStartAnswer>())!;
        var cookie = started.Headers.GetValues(HeaderNames.SetCookie).Single().Split(';')[0];

        using var message = new HttpRequestMessage(HttpMethod.Post, SignInRoutes.Approve)
        {
            Content = JsonContent.Create(new { request = start.Request }),
        };
        message.Headers.Add(FakeSignInSessions.Header, SourceSession);
        using var client = _sourceHost.GetTestClient();
        using var approved = await client.SendAsync(message);
        var answer = (await approved.Content.ReadFromJsonAsync<SignInApproveAnswer>())!;
        answer.Status.ShouldBe(SignInApproveStatuses.Done);

        using var finished = await _linked.PostAsync(
            SignInRoutes.Finish, new { attemptId = start.AttemptId, release = answer.Release }, cookie);
        finished.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return _app.Rows.Last(row => row.Derived);
    }

    private async Task<bool> HoldsAsync(Guid sessionId, bool isDerived)
    {
        await using var scope = _linked.App.Services.CreateAsyncScope();
        var context = new Microsoft.AspNetCore.Http.DefaultHttpContext { RequestServices = scope.ServiceProvider };
        return await scope.ServiceProvider.GetRequiredService<SignInSessionKeeper>()
            .HoldsAsync(context, sessionId, isDerived, CancellationToken.None);
    }

    private async Task WithLinkedAsync(Func<SignInOnlyTestDbContext, IServiceProvider, Task> action)
    {
        await using var scope = _linked.App.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<SignInOnlyTestDbContext>(), scope.ServiceProvider);
    }

    private async Task WithSourceAsync(Func<SignInSourceTestDbContext, Task> action)
    {
        await using var scope = _sourceHost.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<SignInSourceTestDbContext>());
    }

    private DateTime Now() => _time.GetUtcNow().UtcDateTime;
}
