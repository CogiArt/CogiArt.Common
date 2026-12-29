// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.Retention;
using CogiArt.Common.Api.Tests.AppLink;
using CogiArt.Common.Api.Tests.AppLink.SignIn;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Retention;

/// <summary>An app that takes only the sign-in follows the house over the link root made, with a place of its own for the value.</summary>
[TestFixture]
[NonParallelizable]
public class ConversationRetentionSignInOnlyTests
{
    private const string AppOrigin = "http://127.0.0.1:5100";

    private ManualTimeProvider _time = null!;
    private WebApplication _source = null!;
    private ConversationRetentionWire _wire = null!;
    private AuthTestHost _app = null!;
    private HttpClient _sourceOwner = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        FakeKeptConversationRetention.Kept = null;
        _time = new ManualTimeProvider(DateTimeOffset.UtcNow);
        _source = await AppLinkSourceHost.StartAsync<ConversationRetentionSourceTestDbContext>(
            new FakeSharedProviders(), time: _time,
            services: services => services.AddSingleton<IStartupFilter, LoopbackConnectionFilter>(),
            configure: options => options.ConversationRetention.Enabled = true,
            map: app =>
            {
                app.MapCogiArtCommonAppLinkSource(
                    TestOwnerAuthenticationHandler.SchemeName, KcAppLinkFreshSignIn.Policy(AppLinkTestSignIn.FreshPolicy), (_, _) => { });
                app.MapCogiArtCommonConversationRetention(
                    (route, _) => route.RequireScheme(TestOwnerAuthenticationHandler.SchemeName));
            });
        _sourceOwner = _source.GetTestClient();
        _sourceOwner.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
        _wire = new ConversationRetentionWire(_source.GetTestServer().CreateHandler());
    }

    [TearDown]
    public async Task TearDown()
    {
        _sourceOwner.Dispose();
        await _app.DisposeAsync();
        await _source.DisposeAsync();
        _wire.Dispose();
    }

    [Test]
    public async Task The_setting_says_that_a_change_without_a_proof_of_its_own_takes_none()
    {
        _app = await StartAppAsync(keeps: true);

        var view = await _sourceOwner.GetFromJsonAsync<ConversationRetentionView>("/" + ConversationRetentionRoutes.Retention);

        view!.ProofPerChange.ShouldBeFalse();
    }

    [Test]
    public async Task It_follows_the_house_at_every_check_and_asks_for_this_section_only()
    {
        _app = await StartAppAsync(keeps: true);
        await PairAsync();
        await SetAtHouseAsync(365);

        (await Retention.ExpiredAtOrBeforeFreshAsync(Now, CancellationToken.None)).ShouldBe(Now.AddDays(-365));

        await SetAtHouseAsync(30);
        _time.Advance(TimeSpan.FromHours(24));

        // No deletion run: the regular check alone brings it.
        await EventuallyAsync(() => Retention.Days == 30);
        _wire.Paths.ShouldContain("/" + AppLinkRoutes.ConversationRetentionSection);
        // Besides root's pairing and the sign-in's own question, this one section and nothing else.
        _wire.Paths.Distinct().ShouldBeSubsetOf(
            ["/" + AppLinkRoutes.ConversationRetentionSection, "/" + AppLinkRoutes.Exchange, "/" + SignInRoutes.Status]);
    }

    [Test]
    public async Task A_house_already_on_5_days_shortens_only_after_24_hours()
    {
        await SetAtHouseAsync(5);
        _time.Advance(TimeSpan.FromHours(24));
        _app = await StartAppAsync(keeps: true);
        await PairAsync();

        (await Retention.ExpiredAtOrBeforeFreshAsync(Now, CancellationToken.None)).ShouldBe(Now.AddDays(-92));
        _time.Advance(TimeSpan.FromHours(24));
        (await Retention.ExpiredAtOrBeforeFreshAsync(Now, CancellationToken.None)).ShouldBe(Now.AddDays(-5));
    }

    [Test]
    public async Task Without_a_place_of_its_own_it_keeps_92_days_and_asks_nothing()
    {
        _app = await StartAppAsync(keeps: false);
        await PairAsync();
        await SetAtHouseAsync(365);

        (await Retention.ExpiredAtOrBeforeFreshAsync(Now, CancellationToken.None)).ShouldBe(Now.AddDays(-92));
        _wire.Paths.ShouldNotContain(path => path.EndsWith(AppLinkRoutes.ConversationRetentionSection, StringComparison.Ordinal));
    }

    private IConversationRetention Retention => _app.App.Services.GetRequiredService<IConversationRetention>();

    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    private async Task SetAtHouseAsync(int days)
    {
        using var response = await _sourceOwner.PutAsJsonAsync(ConversationRetentionRoutes.Retention, new { days });
        response.EnsureSuccessStatusCode();
    }

    // Root's pairing: the house offers a code, the app takes it.
    private async Task PairAsync()
    {
        await using var offering = _source.Services.CreateAsyncScope();
        var (_, created) = await offering.ServiceProvider.GetRequiredService<AppLinkSourceService>()
            .OfferPairingAsync(LinkedAppProbe.AppName, AppOrigin, CancellationToken.None);
        await using var pairing = _app.App.Services.CreateAsyncScope();
        (await pairing.ServiceProvider.GetRequiredService<AppLinkPairingService>()
            .PairAsync(created!.Code, CancellationToken.None)).ShouldBe(AppLinkPairingOutcome.Paired);
    }

    private async Task EventuallyAsync(Func<bool> holds)
    {
        for (var attempt = 0; attempt < 200 && !holds(); attempt++)
        {
            _time.Advance(AppLinkLimits.DefaultCheckInterval);
            await Task.Delay(TimeSpan.FromMilliseconds(50));
        }

        holds().ShouldBeTrue();
    }

    private Task<AuthTestHost> StartAppAsync(bool keeps)
    {
        var sessions = new FakeAppSessions { Now = Now };
        return AuthTestHost.StartAsync<SignInOnlyTestDbContext>(
            time: _time,
            common: options =>
            {
                options.AppLink.SignInOnlyEnabled = true;
                options.AppLink.SecretPurpose = "tests.app-link.v1";
                options.AppLink.AppName = LinkedAppProbe.AppName;
                options.AppLink.ReturnOrigin = AppOrigin;
            },
            services: services =>
            {
                services.AddSingleton<ISignInAppSessions>(sessions);
                services.AddSingleton<IAppSessionRestriction>(sessions);
                services.AddSingleton<IOwnerSecurityNotices>(new FakeSecurityNotices());
                if (keeps)
                {
                    services.AddCogiArtCommonKeptConversationRetention<FakeKeptConversationRetention>();
                }

                services.AddSingleton<AppLinkNameResolver>(new FixedNameResolver());
                services.AddOptions<HttpClientFactoryOptions>(AppLinkHttpClientNames.SourceOfThisServer)
                    .PostConfigure<AppLinkThisMachineDialer>((options, dialer) =>
                    {
                        options.HandlerLifetime = Timeout.InfiniteTimeSpan;
                        options.HttpMessageHandlerBuilderActions.Add(
                            builder => builder.PrimaryHandler = new ThisMachineStandIn(dialer, _wire));
                    });
                services.PostConfigure<HttpClientFactoryOptions>(AppLinkHttpClientNames.Source, options =>
                {
                    options.HandlerLifetime = Timeout.InfiniteTimeSpan;
                    options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = _wire);
                });
            },
            map: host => host.MapCogiArtCommonSignInOnly((_, _) => { }));
    }
}
