// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>An app with sessions of its own that takes the owner's proof from a real source: which session becomes fresh, and which never.</summary>
[TestFixture]
[Category("Integration")]
public sealed class SignInFreshAppTests
{
    private ManualTimeProvider _time = null!;
    private LogCapture _logs = null!;
    private SignInProofHouse _house = null!;
    private SignInTestLink _link = null!;
    private SwitchableSourceHandler _wire = null!;
    private FakeAppSessions _app = null!;
    private AuthTestHost _linked = null!;
    private Guid _session;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(DateTimeOffset.UtcNow);
        _logs = new LogCapture();
        _house = await SignInProofHouse.StartAsync(_time, _logs);
        _link = await SignInTestLink.CreateAsync(_house.Host.App);
        _wire = new SwitchableSourceHandler(_house.Host.App.GetTestServer().CreateHandler());
        _app = new FakeAppSessions { TakesProofOfHouse = true };
        _linked = await StartLinkedAsync();
        await ConnectAsync();
        Follow();
        _session = await _app.OpenOwnAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await _linked.DisposeAsync();
        await _house.DisposeAsync();
        _wire.Dispose();
    }

    [Test]
    public async Task A_proof_at_the_house_makes_the_asking_session_fresh_and_no_other()
    {
        var other = await _app.OpenOwnAsync();
        var attempt = await StartAsync();
        attempt.HousePage.ShouldBe("https://source.example.com/allow");
        attempt.Request.ShouldEndWith(".fresh");
        var release = await _house.ProvenAsync(attempt.Request);

        using var response = await FinishAsync(attempt, release);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await response.Content.ReadAsStringAsync()).ShouldBe("{\"kind\":\"fresh\"}");
        (await _app.IsFreshAsync(_session)).ShouldBeTrue();
        (await _app.IsFreshAsync(other)).ShouldBeFalse();
        (await _app.IsConfirmedByPasskeyAsync(_session)).ShouldBeFalse();
        _app.Rows.Count.ShouldBe(2);
        Follow();
        _app.Now += TimeSpan.FromMinutes(15);
        (await _app.IsFreshAsync(_session)).ShouldBeFalse();

        await ShouldStartAgainAsync(attempt, release);
    }

    [Test]
    public async Task A_derived_session_gets_the_proof_too()
    {
        _session = Guid.NewGuid();
        await _app.AddDerivedAsync(new DefaultHttpContext(), _session, _app.Now.AddDays(1), (await _app.OwnerStampAsync(CancellationToken.None))!);
        var attempt = await StartAsync();

        using var response = await FinishAsync(attempt, await _house.ProvenAsync(attempt.Request));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await _app.IsFreshAsync(_session)).ShouldBeTrue();
    }

    [TestCase("N")]
    [TestCase("D")]
    public async Task The_attempt_is_taken_as_the_request_names_it_and_with_hyphens(string format)
    {
        var attempt = await StartAsync();
        var named = attempt.Request.Split('.')[2];
        named.ShouldBe(attempt.AttemptId.ToString("N"));
        var release = await _house.ProvenAsync(attempt.Request);

        using var response = await PostAsync(
            SignInRoutes.Finish, new { attemptId = format == "N" ? named : attempt.AttemptId.ToString(format), release }, _session, attempt.Cookie);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Start_names_the_attempt_as_the_request_does()
    {
        using var response = await PostAsync(SignInRoutes.FreshStart, null, _session);
        var answer = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();

        answer.GetProperty("attemptId").GetString().ShouldBe(answer.GetProperty("request").GetString()!.Split('.')[2]);
    }

    [Test]
    public async Task Another_session_of_the_same_browser_cannot_take_the_proof()
    {
        var other = await _app.OpenOwnAsync();
        var attempt = await StartAsync();
        var release = await _house.ProvenAsync(attempt.Request);

        await ShouldStartAgainAsync(attempt, release, other);
        await ShouldStartAgainAsync(attempt, release, null);

        (await _app.IsFreshAsync(other)).ShouldBeFalse();
        using var response = await FinishAsync(attempt, release);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Without_a_session_or_with_an_emergency_one_nothing_is_asked()
    {
        var calls = 0;
        _wire.Before = _ => Task.FromResult(++calls);
        using var without = await PostAsync(SignInRoutes.FreshStart, null, null);
        _app.Restricted.Add(_session);
        using var restricted = await PostAsync(SignInRoutes.FreshStart, null, _session);

        without.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        restricted.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await restricted.Content.ReadAsStringAsync()).ShouldBe("{\"reason\":\"restricted\"}");
        restricted.Headers.Contains(HeaderNames.SetCookie).ShouldBeFalse();
        calls.ShouldBe(0);
    }

    [Test]
    public async Task A_session_that_became_restricted_or_ended_gets_nothing()
    {
        var attempt = await StartAsync();
        var release = await _house.ProvenAsync(attempt.Request);
        _app.Restricted.Add(_session);
        await ShouldStartAgainAsync(attempt, release);
        _app.Restricted.Clear();
        _app.Rows.Single(row => row.Id == _session).Ended = true;

        await ShouldStartAgainAsync(attempt, release);

        (await _app.IsFreshAsync(_session)).ShouldBeFalse();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_session_that_ends_or_becomes_restricted_while_the_house_answers_gets_nothing(bool restricted)
    {
        var attempt = await StartAsync();
        var release = await _house.ProvenAsync(attempt.Request);
        _wire.Before = _ =>
        {
            _app.Rows.Single(row => row.Id == _session).Ended = !restricted;
            if (restricted)
            {
                _app.Restricted.Add(_session);
            }

            return Task.CompletedTask;
        };

        await ShouldStartAgainAsync(attempt, release);

        (await _app.IsFreshAsync(_session)).ShouldBeFalse();
    }

    [Test]
    public async Task Without_a_yes_or_with_a_wrong_release_nothing_becomes_fresh()
    {
        var attempt = await StartAsync();

        await ShouldStartAgainAsync(attempt, SignInReleaseValue.Create().Format());
        await _house.ProvenAsync(attempt.Request);
        await ShouldStartAgainAsync(attempt, SignInReleaseValue.Create().Format());

        (await _app.IsFreshAsync(_session)).ShouldBeFalse();
    }

    [Test]
    public async Task Another_browser_cannot_finish()
    {
        var attempt = await StartAsync();
        var release = await _house.ProvenAsync(attempt.Request);

        using var response = await PostAsync(SignInRoutes.Finish, new { attemptId = attempt.AttemptId, release }, _session);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await _app.IsFreshAsync(_session)).ShouldBeFalse();
    }

    [Test]
    public async Task A_second_start_voids_the_first_and_five_minutes_end_it()
    {
        var first = await StartAsync();
        var second = await StartAsync();

        await ShouldStartAgainAsync(first, await _house.ProvenAsync(first.Request));

        _time.Advance(SignInLimits.AttemptLifetime);
        Follow();
        await ShouldStartAgainAsync(second, SignInReleaseValue.Create().Format());
    }

    [Test]
    public async Task Anonymous_attempts_do_not_keep_the_owner_from_the_proof()
    {
        for (var index = 0; index < SignInLimits.MaxOpenAttempts; index++)
        {
            using var anonymous = await _linked.PostAsync(SignInRoutes.Start, address: $"192.0.2.{index + 1}");
            anonymous.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var attempt = await StartAsync();

        using var response = await FinishAsync(attempt, await _house.ProvenAsync(attempt.Request));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Signing_out_at_the_app_drops_the_proof_that_is_under_way()
    {
        var attempt = await StartAsync();
        var release = await _house.ProvenAsync(attempt.Request);
        await using (var scope = _linked.App.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<SignInSessionKeeper>()
                .SigningOutAsync(new DefaultHttpContext { RequestServices = scope.ServiceProvider }, _session);
        }

        await ShouldStartAgainAsync(attempt, release);
        (await _app.IsFreshAsync(_session)).ShouldBeFalse();
    }

    [Test]
    public async Task Signing_out_everywhere_at_the_house_ends_the_proof()
    {
        var attempt = await StartAsync();
        var release = await _house.ProvenAsync(attempt.Request);
        await _house.SignOutEverywhereAsync();

        await ShouldStartAgainAsync(attempt, release);
    }

    [Test]
    public async Task After_an_answer_that_did_not_arrive_the_same_finish_works()
    {
        var attempt = await StartAsync();
        var release = await _house.ProvenAsync(attempt.Request);
        _wire.Instead = _ => throw new HttpRequestException("off");
        using var unreachable = await FinishAsync(attempt, release);
        _wire.Instead = null;

        using var again = await FinishAsync(attempt, release);

        (await unreachable.Content.ReadAsStringAsync()).ShouldBe("{\"reason\":\"unreachable\"}");
        again.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task An_older_house_refuses_the_start_and_leaves_no_attempt()
    {
        _wire.Instead = _ => new HttpResponseMessage(HttpStatusCode.BadRequest);
        (await RefusedStartAsync()).ShouldBe(SignInStartReasons.Unreachable);
        _wire.Instead = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };
        (await RefusedStartAsync()).ShouldBe(SignInStartReasons.Unreachable);
    }

    [Test]
    public async Task A_link_without_the_right_or_ended_gives_its_reason()
    {
        await _house.UseAsync((context, _) => context.Set<AppLinkClient>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.AllowedSections, "ai-providers")));
        (await RefusedStartAsync()).ShouldBe(SignInStartReasons.NoRight);
        await _house.UseAsync((context, _) => context.Set<AppLinkClient>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.State, AppLinkClientState.Revoked)));

        (await RefusedStartAsync()).ShouldBe(SignInStartReasons.LinkEnded);
    }

    [Test]
    public async Task An_app_that_takes_no_proof_starts_none()
    {
        _app.TakesProofOfHouse = false;

        using var response = await PostAsync(SignInRoutes.FreshStart, null, _session);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task The_start_has_the_write_guard_the_origin_rule_and_the_flood_limit()
    {
        foreach (var (header, value) in new[] { ("Origin", "http://elsewhere.example"), ("Sec-Fetch-Site", "cross-site"), ("Sec-Fetch-Site", "same-site") })
        {
            using var foreign = await PostAsync(SignInRoutes.FreshStart, null, _session, change: message =>
            {
                message.Headers.Remove("Sec-Fetch-Site");
                message.Headers.Add(header, value);
            });
            foreign.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            foreign.Headers.Contains(HeaderNames.SetCookie).ShouldBeFalse();
        }

        using var unguarded = await PostAsync(
            SignInRoutes.FreshStart, null, _session, change: message => message.Headers.Add(SignInProofHouse.NoGuardHeader, "1"));
        unguarded.StatusCode.ShouldBe((HttpStatusCode)418);

        for (var index = 0; index < CogiArt.Common.Api.Auth.Web.KcAuthFloodGate.PermitsPerWindow; index++)
        {
            using var _ = await PostAsync(SignInRoutes.FreshStart, null, null);
        }

        using var flooded = await PostAsync(SignInRoutes.FreshStart, null, _session);
        flooded.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Test]
    public async Task No_secret_of_a_proof_reaches_a_log_line()
    {
        var attempt = await StartAsync();
        var release = await _house.ProvenAsync(attempt.Request);
        using var response = await FinishAsync(attempt, release);

        SecretLeakScan.FindLeak(
            [], [("verifier", attempt.Cookie[(attempt.Cookie.IndexOf('=') + 1)..]), ("release value", release), ("request", attempt.Request)],
            [], _logs.Entries).ShouldBeNull();
    }

    private void Follow() => _app.Now = _time.GetUtcNow().UtcDateTime;

    private async Task<SignInAttemptAnswer> StartAsync()
    {
        using var response = await PostAsync(SignInRoutes.FreshStart, null, _session);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var answer = (await response.Content.ReadFromJsonAsync<SignInStartAnswer>())!;
        return new SignInAttemptAnswer(
            answer.AttemptId, answer.Request, response.Headers.GetValues(HeaderNames.SetCookie).Single().Split(';')[0], answer.HousePage);
    }

    private async Task<string> RefusedStartAsync()
    {
        using var response = await PostAsync(SignInRoutes.FreshStart, null, _session);
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        response.Headers.Contains(HeaderNames.SetCookie).ShouldBeFalse();
        return (await response.Content.ReadFromJsonAsync<SignInRefusal>())!.Reason;
    }

    private Task<HttpResponseMessage> FinishAsync(SignInAttemptAnswer attempt, string release) =>
        PostAsync(SignInRoutes.Finish, new { attemptId = attempt.AttemptId, release }, _session, attempt.Cookie);

    private Task ShouldStartAgainAsync(SignInAttemptAnswer attempt, string release) => ShouldStartAgainAsync(attempt, release, _session);

    private async Task ShouldStartAgainAsync(SignInAttemptAnswer attempt, string release, Guid? session)
    {
        using var response = await PostAsync(SignInRoutes.Finish, new { attemptId = attempt.AttemptId, release }, session, attempt.Cookie);
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).ShouldBe("{\"reason\":\"start-again\"}");
    }

    private Task<HttpResponseMessage> PostAsync(
        string route, object? body, Guid? session, string? cookie = null, Action<HttpRequestMessage>? change = null)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, route);
        message.Headers.Add("Sec-Fetch-Site", "same-origin");
        message.Content = body is null ? null : JsonContent.Create(body);
        var cookies = string.Join("; ", new[] { cookie, session is { } id ? $"{FakeAppSessions.Cookie}={id}" : null }.OfType<string>());
        if (cookies.Length > 0)
        {
            message.Headers.Add(HeaderNames.Cookie, cookies);
        }

        change?.Invoke(message);
        return _linked.Client.SendAsync(message);
    }

    private Task<AuthTestHost> StartLinkedAsync() =>
        AuthTestHost.StartAsync<SignInOnlyTestDbContext>(
            time: _time, logs: _logs,
            common: options =>
            {
                options.AppLink.SignInOnlyEnabled = true;
                options.AppLink.SecretPurpose = "tests.app-link.v1";
                options.AppLink.AppName = LinkedAppProbe.AppName;
                options.AppLink.ReturnOrigin = "http://127.0.0.1:5100";
            },
            services: services =>
            {
                services.AddSingleton<ISignInAppSessions>(_app);
                services.AddSingleton<IAppSessionRestriction>(_app);
                services.AddSingleton<AppLinkNameResolver>(new FixedNameResolver());
                services.AddOptions<HttpClientFactoryOptions>(AppLinkHttpClientNames.SourceOfThisServer)
                    .PostConfigure<AppLinkThisMachineDialer>((options, dialer) =>
                    {
                        options.HandlerLifetime = Timeout.InfiniteTimeSpan;
                        options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = new ThisMachineStandIn(dialer, _wire));
                    });
            },
            map: host => host.MapCogiArtCommonSignInOnly((endpoint, _) => endpoint.AddEndpointFilter(async (context, next) =>
                context.HttpContext.Request.Headers.ContainsKey(SignInProofHouse.NoGuardHeader)
                    ? Results.StatusCode(StatusCodes.Status418ImATeapot)
                    : await next(context))));

    private async Task ConnectAsync()
    {
        await using var scope = _linked.App.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<SignInOnlyTestDbContext>();
        var protector = scope.ServiceProvider.GetRequiredService<AppLinkSecretProtector>();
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
    }
}
