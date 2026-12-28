// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Routing;
using CogiArt.Common.Api.Hosting;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Serialization;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Source;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Devices;
using CogiArt.Common.Api.Devices.Endpoints;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Tasks;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.McpClient.Endpoints;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Shared.Consent;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Devices;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.McpClient;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>
/// An app with the library's sessions whose owner signs in at the house: what a proof given there opens, what it never opens, and that the
/// house is asked right before a sensitive step. The page of the house is stood in for by its service; its checks have tests of their own.
/// </summary>
[TestFixture]
[Category("Integration")]
public sealed class SignInFreshLibraryTests
{
    private const string HouseSession = "session-1";
    private const string HouseUnreachable = "house-unreachable";
    private const string NoProof = "no-proof";
    private const string AnyId = "8c1f0a52-3f0e-4b52-9d6a-0d8f2b1c7e11";
    private const string CloudAddress = "https://ai.example.com/v1/";
    private const string LocalAddress = "http://localhost:11434/v1/";

    private const string WritingTask = "writing";
    private const string Local = "local";
    private const string Cloud = "cloud";
    private const string OtherCloud = "other-cloud";
    private const string HouseCloud = "house-cloud";
    private const string HouseLocal = "house-local";

    private static readonly CloudSpeechModel CloudSpeech = CloudSpeechModels.All[0];

    private readonly FakeCorrectionModel _correction = FakeCorrectionModel.Says("text");
    private FakeCloudSpeechProviderSource _cloudSpeech = null!;
    private AfterReadInterceptor _afterRead = null!;
    private ManualTimeProvider _time = null!;
    private FakeSignInSessions _sessions = null!;
    private WebApplication _house = null!;
    private SignInTestLink _link = null!;
    private SwitchableSourceHandler _wire = null!;
    private AuthTestHost _app = null!;
    private string _cookie = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(DateTimeOffset.UtcNow);
        _sessions = new FakeSignInSessions();
        _sessions.Living[HouseSession] = new SignInSourceSession(HouseSession, false, Now().AddDays(6));
        _house = await AppLinkSourceHost.StartAsync(
            new FakeSharedProviders(), time: _time,
            services: services =>
            {
                services.AddDbContext<SignInSourceTestDbContext>(options =>
                    options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
                services.AddSingleton<ISignInSourceSessions>(_sessions);
                services.AddScoped(provider => new SignInSourceTestDbContextAccessor(provider.GetRequiredService<SignInSourceTestDbContext>()));
                services.AddCogiArtCommonSignInSource<SignInSourceTestDbContext>();
            },
            map: app =>
            {
                app.MapCogiArtCommonAppLinkSource(
                    TestOwnerAuthenticationHandler.SchemeName, KcAppLinkFreshSignIn.Policy(AppLinkTestSignIn.FreshPolicy), (_, _) => { });
                app.MapCogiArtCommonSignInSource((_, _) => { });
            });
        OfferProof(true);
        _link = await SignInTestLink.CreateAsync(_house);
        _wire = new SwitchableSourceHandler(_house.GetTestServer().CreateHandler());
        _app = await StartAppAsync();
        await ConnectAsync();
        _cookie = await SignInAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await _app.DisposeAsync();
        await _house.DisposeAsync();
        _wire.Dispose();
    }

    [Test]
    public void Every_writing_route_states_its_kind()
    {
        KcWriteKinds.Unclassified(_app.App.Services.GetRequiredService<EndpointDataSource>().Endpoints).ShouldBeEmpty();
        KcWriteKinds.Unclassified(_house.Services.GetRequiredService<EndpointDataSource>().Endpoints).ShouldBeEmpty();
    }

    [Test]
    public void Deleting_what_holds_a_key_or_token_is_done_on_the_own_page() =>
        new[] { _app.App.Services, _house.Services }
            .SelectMany(services => services.GetRequiredService<EndpointDataSource>().Endpoints)
            .OfType<RouteEndpoint>()
            .Where(route => route.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Contains(HttpMethods.Delete) == true
                && KcWriteKinds.Of(route) == KcWriteKind.OwnPage)
            .Select(route => route.RoutePattern.RawText!.TrimStart('/'))
            .Distinct(StringComparer.Ordinal)
            .ShouldBe(
                [LlmRoutes.Provider, McpClientRoutes.Connection, McpRoutes.Token, DevicesRoutes.Device, AppLinkRoutes.Client, AppLinkRoutes.Source],
                ignoreOrder: true);

    [Test]
    public async Task A_proof_at_the_house_opens_the_sensitive_steps_for_a_quarter_of_an_hour()
    {
        await ShouldRefuseAsync(await CreateTokenAsync(), KcFreshSignIn.HeaderValue);

        await ProveAsync();

        using var created = await CreateTokenAsync();
        created.IsSuccessStatusCode.ShouldBeTrue(await created.Content.ReadAsStringAsync());
        // Never on the limit itself: the database rounds the stored time.
        _time.Advance(TimeSpan.FromMinutes(OwnerSessionDefaults.FreshMinutes) - TimeSpan.FromSeconds(1));
        using var last = await CreateTokenAsync();
        last.IsSuccessStatusCode.ShouldBeTrue(await last.Content.ReadAsStringAsync());
        _time.Advance(TimeSpan.FromSeconds(2));
        await ShouldRefuseAsync(await CreateTokenAsync(), KcFreshSignIn.HeaderValue);
    }

    [Test]
    public async Task Disconnecting_needs_the_proof_and_works_with_it()
    {
        await ShouldRefuseAsync(await DisconnectAsync(), KcFreshSignIn.HeaderValue);

        await ProveAsync();

        using var disconnected = await DisconnectAsync();
        disconnected.IsSuccessStatusCode.ShouldBeTrue(await disconnected.Content.ReadAsStringAsync());
    }

    [TestCase(AuthRoutes.Password)]
    [TestCase(AuthRoutes.StepUp)]
    [TestCase(AuthRoutes.TotpEnrolment)]
    [TestCase(AuthRoutes.Totp)]
    [TestCase(AuthRoutes.TotpDisable)]
    [TestCase(AuthRoutes.RecoveryCodes)]
    public async Task The_own_door_stays_closed_also_with_a_proof(string route)
    {
        await ProveAsync();

        await ShouldRefuseAsync(
            await _app.PostAsync("/" + route, new { password = AuthTestHost.Password, code = "123456" }, _cookie), KcFreshSignIn.NotFromHereValue);
    }

    [Test]
    public async Task A_sign_out_everywhere_at_the_house_counts_at_the_next_sensitive_step()
    {
        await ProveAsync();
        _time.Advance(TimeSpan.FromSeconds(1));
        _sessions.SignedOutEverywhereUtc = Now();
        _sessions.Living.Clear();

        using var refused = await CreateTokenAsync();

        refused.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ActiveSessionsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Without_an_answer_of_the_house_a_sensitive_step_stays_closed_and_says_so()
    {
        await ProveAsync();
        _wire.Instead = _ => throw new HttpRequestException("off");

        await ShouldRefuseAsync(await CreateTokenAsync(), HouseUnreachable);

        _wire.Instead = null;
        using var created = await CreateTokenAsync();
        created.IsSuccessStatusCode.ShouldBeTrue(await created.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task The_house_is_not_asked_for_a_step_that_needs_the_proof_first()
    {
        var calls = 0;
        _wire.Before = _ => Task.FromResult(++calls);

        await ShouldRefuseAsync(await CreateTokenAsync(), KcFreshSignIn.HeaderValue);

        calls.ShouldBe(0);
    }

    [TestCase(OwnerAuthMethod.Linked)]
    [TestCase(OwnerAuthMethod.EmergencyLink)]
    public async Task A_restricted_session_gets_no_proof(OwnerAuthMethod method)
    {
        await WithAppAsync((context, _) => context.Set<OwnerSession>().ExecuteUpdateAsync(set => set
            .SetProperty(session => session.RecoveryRestricted, true).SetProperty(session => session.AuthMethod, method)));

        using var start = await _app.PostAsync("/" + SignInRoutes.FreshStart, cookie: _cookie);

        start.IsSuccessStatusCode.ShouldBeFalse();
        await WithAppAsync(async (context, services) =>
        {
            var id = await context.Set<OwnerSession>().Select(session => session.Id).SingleAsync();
            (await services.GetRequiredService<ISignInLinkedSessions>().ConfirmAtSourceAsync(id, Now())).ShouldBeFalse();
        });
    }

    [TestCase(OwnerAuthMethod.Linked, true, HttpStatusCode.Forbidden)]
    [TestCase(OwnerAuthMethod.EmergencyLink, true, HttpStatusCode.Forbidden)]
    [TestCase(OwnerAuthMethod.EmergencyLink, false, HttpStatusCode.Forbidden)]
    [TestCase(OwnerAuthMethod.Linked, false, HttpStatusCode.OK)]
    public async Task Only_a_full_session_reads_the_other_apps(OwnerAuthMethod method, bool restricted, HttpStatusCode expected)
    {
        await WithAppAsync((context, _) => context.Set<OwnerSession>().ExecuteUpdateAsync(set => set
            .SetProperty(session => session.RecoveryRestricted, restricted).SetProperty(session => session.AuthMethod, method)));

        using var answer = await _app.SendAsync(HttpMethod.Get, "/" + SignInRoutes.Apps, null, _cookie);
        using var anonymous = await _app.SendAsync(HttpMethod.Get, "/" + SignInRoutes.Apps, null, null);

        answer.StatusCode.ShouldBe(expected);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_app_whose_owner_does_not_sign_in_at_the_house_names_no_other_apps()
    {
        await WithAppAsync((context, _) => context.Set<OwnerAccount>()
            .ExecuteUpdateAsync(set => set.SetProperty(owner => owner.SignInAtHouse, false)));

        using var answer = await _app.SendAsync(HttpMethod.Get, "/" + SignInRoutes.Apps, null, _cookie);

        answer.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await answer.Content.ReadAsStringAsync()).ShouldBe("{\"apps\":[]}");
    }

    [Test]
    public async Task A_session_that_became_restricted_or_ended_is_not_confirmed()
    {
        await WithAppAsync(async (context, services) =>
        {
            var sessions = services.GetRequiredService<ISignInLinkedSessions>();
            var id = await context.Set<OwnerSession>().Select(session => session.Id).SingleAsync();
            await context.Set<OwnerSession>().ExecuteUpdateAsync(set => set.SetProperty(session => session.RevokedUtc, Now()));

            (await sessions.ConfirmAtSourceAsync(id, Now())).ShouldBeFalse();
            (await sessions.ConfirmAtSourceAsync(Guid.NewGuid(), Now())).ShouldBeFalse();
        });
    }

    [Test]
    public async Task An_app_whose_owner_does_not_sign_in_at_the_house_takes_no_proof_from_it()
    {
        await WithAppAsync((context, _) => context.Set<OwnerAccount>()
            .ExecuteUpdateAsync(set => set.SetProperty(owner => owner.SignInAtHouse, false)));

        using var start = await _app.PostAsync("/" + SignInRoutes.FreshStart, cookie: _cookie);

        start.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_house_that_gives_no_proof_has_a_reason_of_its_own()
    {
        OfferProof(false);
        (await RefusedStartAsync()).ShouldBe(NoProof);

        await using var scope = _house.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SignInSourceTestDbContext>().Set<AppLinkClient>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.AllowedSections, "ai-providers"));
        (await RefusedStartAsync()).ShouldBe(SignInStartReasons.NoRight);
    }

    [Test]
    public async Task Proof_already_given_holds_when_the_house_stops_giving_any()
    {
        await ProveAsync();
        OfferProof(false);

        using var created = await CreateTokenAsync();

        created.IsSuccessStatusCode.ShouldBeTrue(await created.Content.ReadAsStringAsync());
        (await RefusedStartAsync()).ShouldBe(NoProof);
    }

    [Test]
    public async Task A_finish_with_another_session_makes_neither_fresh()
    {
        var other = await SignInAsync();
        var (attempt, release) = await ApprovedProofAsync();

        using var finished = await FinishAsync(attempt, release, other);

        finished.IsSuccessStatusCode.ShouldBeFalse();
        await ShouldRefuseAsync(await CreateTokenAsync(), KcFreshSignIn.HeaderValue);
        await ShouldRefuseAsync(await CreateTokenAsync(other), KcFreshSignIn.HeaderValue);
    }

    [Test]
    public async Task A_finish_sent_again_does_not_prolong_the_proof()
    {
        var (attempt, release) = await ApprovedProofAsync();
        using var first = await FinishAsync(attempt, release, _cookie);
        _time.Advance(TimeSpan.FromMinutes(1));

        using var second = await FinishAsync(attempt, release, _cookie);

        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        second.IsSuccessStatusCode.ShouldBeFalse();
        _time.Advance(TimeSpan.FromMinutes(OwnerSessionDefaults.FreshMinutes) - TimeSpan.FromSeconds(30));
        await ShouldRefuseAsync(await CreateTokenAsync(), KcFreshSignIn.HeaderValue);
    }

    [Test]
    public async Task Of_two_finishes_at_once_one_counts()
    {
        var (attempt, release) = await ApprovedProofAsync();

        var finished = await Task.WhenAll(FinishAsync(attempt, release, _cookie), FinishAsync(attempt, release, _cookie));

        finished.Count(response => response.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        using var created = await CreateTokenAsync();
        created.IsSuccessStatusCode.ShouldBeTrue(await created.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Choosing_a_cloud_speech_model_needs_the_proof_and_everything_else_about_speech_does_not()
    {
        var cloud = new { engine = "LocalStt", recognitionModel = CloudSpeech.Id, recognitionHost = "cloud.test" };
        await ShouldRefuseAsync(await PutAsync(SpeechRoutes.Settings, cloud), KcFreshSignIn.HeaderValue);
        await WithAppAsync(async (context, _) => (await context.Set<SpeechSetting>().AnyAsync()).ShouldBeFalse());

        await ProveAsync();
        await ShouldSaveAsync(SpeechRoutes.Settings, cloud);

        _time.Advance(TimeSpan.FromHours(1));
        await ShouldSaveAsync(SpeechRoutes.Settings, new { engine = "LocalStt", recognitionModel = CloudSpeech.Id, pauseMs = 900 });
        await ShouldSaveAsync(SpeechRoutes.Settings, new { engine = "None", recognitionModel = CloudSpeech.Id });
        await ShouldRefuseAsync(await PutAsync(SpeechRoutes.Settings, cloud), KcFreshSignIn.HeaderValue);
    }

    [Test]
    public async Task Agreeing_to_a_cloud_service_needs_the_proof_and_withdrawing_does_not()
    {
        var question = new { kind = "recognition", service = "Any", host = "cloud.test" };
        await ShouldRefuseAsync(await _app.PostAsync("/" + SpeechRoutes.CloudConsent, question, _cookie), KcFreshSignIn.HeaderValue);
        using var withdrawn = await _app.SendAsync(HttpMethod.Delete, "/" + SpeechRoutes.CloudConsent, question, _cookie);
        withdrawn.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await ProveAsync();

        using var agreed = await _app.PostAsync("/" + SpeechRoutes.CloudConsent, question, _cookie);
        agreed.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Taking_the_default_model_of_the_house_needs_the_proof_and_declining_it_does_not()
    {
        static object Answer(bool adopt) => new { modelId = "gpt", provider = "Any", host = "ai.example.com", adopt };
        await ShouldRefuseAsync(await _app.PostAsync("/" + AppLinkRoutes.SourceDefault, Answer(true), _cookie), KcFreshSignIn.HeaderValue);
        using var declined = await _app.PostAsync("/" + AppLinkRoutes.SourceDefault, Answer(false), _cookie);
        declined.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        await ProveAsync();

        using var taken = await _app.PostAsync("/" + AppLinkRoutes.SourceDefault, Answer(true), _cookie);
        taken.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Switching_an_internet_provider_on_needs_the_proof_and_a_local_one_or_switching_off_does_not()
    {
        await WithAppAsync(async (context, _) =>
        {
            context.AddRange(Provider("cloud", CloudAddress), Provider("local", LocalAddress));
            await context.SaveChangesAsync();
        });
        await ShouldSaveAsync(ProviderPath("local"), new { isEnabled = true });
        await ShouldRefuseAsync(await PutAsync(ProviderPath("cloud"), new { isEnabled = true }), KcFreshSignIn.HeaderValue);
        await WithAppAsync(async (context, _) =>
            (await context.Set<LlmProviderSetting>().SingleAsync(row => row.ProviderId == "cloud")).IsEnabled.ShouldBeFalse());

        await ProveAsync();
        await ShouldSaveAsync(ProviderPath("cloud"), new { isEnabled = true });

        _time.Advance(TimeSpan.FromHours(1));
        await ShouldSaveAsync(ProviderPath("cloud"), new { isEnabled = true, priority = 2 });
        await ShouldSaveAsync(ProviderPath("cloud"), new { isEnabled = false });
    }

    [Test]
    public async Task Switching_the_ai_correction_on_needs_the_proof_only_when_its_model_is_on_the_internet()
    {
        var on = new { engine = "LocalStt", aiCorrection = true };
        var off = new { engine = "LocalStt", aiCorrection = false };
        _correction.CloudService = new SpeechCloudService("Any");
        await ShouldSaveAsync(SpeechRoutes.Settings, off);
        await ShouldRefuseAsync(await PutAsync(SpeechRoutes.Settings, on), KcFreshSignIn.HeaderValue);

        _correction.CloudService = null;
        await ShouldSaveAsync(SpeechRoutes.Settings, on);

        _correction.CloudService = new SpeechCloudService("Any");
        await ShouldSaveAsync(SpeechRoutes.Settings, on);
        await ShouldSaveAsync(SpeechRoutes.Settings, off);
        await ProveAsync();
        await ShouldSaveAsync(SpeechRoutes.Settings, on);
    }

    [TestCase(null, true)]
    [TestCase(true, true)]
    [TestCase(false, false)]
    public async Task Switching_a_tool_connection_on_needs_the_proof_only_when_it_reaches_outside(bool? reachesOutside, bool needsProof)
    {
        var id = Guid.NewGuid();
        await WithAppAsync(async (context, services) =>
        {
            context.Add(new McpClientConnection
            {
                Id = id, OwnerId = services.GetRequiredService<ICurrentOwnerId>().Value, Key = "peer", Name = "Peer",
                BaseUrl = "http://localhost:5999/mcp", Enabled = false, ReachesOutside = reachesOutside, TokenSetUtc = Now(),
                CreatedUtc = Now(), UpdatedUtc = Now(),
            });
            await context.SaveChangesAsync();
        });
        var route = McpClientRoutes.Connection.Replace("{connectionId:guid}", id.ToString(), StringComparison.Ordinal);
        await ShouldSaveAsync(route, new { name = "Renamed", enabled = false });

        if (needsProof)
        {
            await ShouldRefuseAsync(await PutAsync(route, new { name = "Peer", enabled = true }), KcFreshSignIn.HeaderValue);
            await ProveAsync();
        }

        await ShouldSaveAsync(route, new { name = "Peer", enabled = true });
        _time.Advance(TimeSpan.FromHours(1));
        await ShouldSaveAsync(route, new { name = "Again", enabled = true });
        await ShouldSaveAsync(route, new { name = "Again", enabled = false });
        await ShouldRefuseAsync(
            await PutAsync(route, new { name = "Again", enabled = true, reachesOutside = true }), KcFreshSignIn.HeaderValue);
    }

    [TestCase(null, Cloud, true)]
    [TestCase(null, Local, false)]
    [TestCase(Local, Cloud, true)]
    [TestCase(Local, HouseCloud, true)]
    [TestCase(Cloud, OtherCloud, false)]
    [TestCase(Cloud, HouseCloud, true)]
    [TestCase(Cloud, HouseLocal, false)]
    [TestCase(Cloud, Local, false)]
    public async Task Choosing_the_default_model_needs_the_proof_when_content_goes_somewhere_new(string? before, string after, bool needsProof)
    {
        await SeedModelsAsync(before);

        await ShouldNeedProofAsync(needsProof, () => PutAsync(ModelPath(LlmRoutes.ModelDefault, after), new { }));

        (await DefaultAsync()).ShouldBe(ModelOf(after));
    }

    [Test]
    public async Task Choosing_an_internet_model_needs_the_proof_also_while_it_cannot_answer_yet()
    {
        await SeedModelsAsync(Local);
        await WithAppAsync((context, _) => context.Set<LlmProviderSetting>().Where(row => row.ProviderId == Cloud).ExecuteUpdateAsync(set => set
            .SetProperty(row => row.RequiresApiKey, true).SetProperty(row => row.ProtectedApiKey, "no longer opens")));

        await ShouldNeedProofAsync(true, () => PutAsync(ModelPath(LlmRoutes.ModelDefault, Cloud), new { }));

        _time.Advance(TimeSpan.FromHours(1));
        await ShouldSaveAsync(ModelPath(LlmRoutes.ModelDefault, Cloud), new { });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Choosing_an_internet_model_that_is_added_while_the_choice_is_checked_needs_the_proof(bool forTask)
    {
        await SeedModelsAsync(Local);
        const string added = "added";
        _afterRead.Once("ORDER BY l.model_name", () => WithAppAsync(async (context, _) =>
        {
            context.Add(new LlmModelSetting
            {
                Id = Guid.NewGuid(), ModelId = ModelOf(added), ModelName = added, ApiModelId = added, ProviderId = Cloud, IsEnabled = true,
            });
            await context.SaveChangesAsync();
        }));

        using var refused = forTask
            ? await PutAsync(TaskPath(WritingTask), new { modelId = ModelOf(added) })
            : await PutAsync(ModelPath(LlmRoutes.ModelDefault, added), new { });

        _afterRead.Done.ShouldBeTrue();
        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        refused.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.HeaderValue]);
        (await DefaultAsync()).ShouldBe(ModelOf(Local));
        await WithAppAsync(async (context, _) => (await context.Set<LlmTaskModel>().AnyAsync()).ShouldBeFalse());
    }

    [Test]
    public async Task Choosing_an_internet_model_for_a_task_needs_the_proof_also_while_its_provider_waits_for_a_confirmation()
    {
        await SeedModelsAsync(Local);
        await WithAppAsync(async (context, services) =>
        {
            var before = new Dictionary<string, string?> { [HouseCloud] = "https://earlier.example.com/v1/" };
            var provider = await context.Set<LlmProviderSetting>().SingleAsync(row => row.ProviderId == HouseCloud);
            await services.GetRequiredService<LlmProviderRest>().RecordAsync(before, [provider], CancellationToken.None);
            (await services.GetRequiredService<ILlmProviderRest>().IsRestingAsync(provider, CancellationToken.None)).ShouldBeTrue();
        });

        await ShouldNeedProofAsync(true, () => PutAsync(TaskPath(WritingTask), new { modelId = ModelOf(HouseCloud) }));
    }

    [TestCase(WritingTask, Local, null, Cloud, true)]
    [TestCase(WritingTask, Cloud, null, OtherCloud, false)]
    [TestCase(WritingTask, Cloud, null, HouseCloud, true)]
    [TestCase(WritingTask, Cloud, Local, null, true)]
    [TestCase(WritingTask, Local, Cloud, null, false)]
    [TestCase(LlmTaskKeys.SpeechCorrection, Cloud, null, Cloud, true)]
    [TestCase(LlmTaskKeys.SpeechCorrection, Cloud, Local, Cloud, true)]
    [TestCase(LlmTaskKeys.SpeechCorrection, Local, Cloud, OtherCloud, false)]
    [TestCase(LlmTaskKeys.SpeechCorrection, Local, Cloud, HouseCloud, true)]
    [TestCase(LlmTaskKeys.SpeechCorrection, Local, Cloud, Local, false)]
    [TestCase(LlmTaskKeys.SpeechCorrection, Cloud, Local, null, false)]
    public async Task Choosing_the_model_of_a_task_needs_the_proof_when_its_texts_go_somewhere_new(
        string task, string standard, string? before, string? after, bool needsProof)
    {
        await SeedModelsAsync(standard, before is null ? [] : [(task, before)]);

        await ShouldNeedProofAsync(needsProof, () => PutAsync(TaskPath(task), new { modelId = after is null ? null : ModelOf(after) }));
    }

    // A speech task never falls back to another model, so a switched-off provider leaves it without a service rather than with a new one.
    [Test]
    public async Task Switching_the_provider_of_a_speech_task_off_sends_its_texts_nowhere_new_and_takes_no_proof()
    {
        await SeedModelsAsync(Cloud, (LlmTaskKeys.SpeechCorrection, "local-too"));

        await ShouldNeedProofAsync(false, () => PutAsync(ProviderPath("local-too"), new { isEnabled = false }));
    }

    [TestCase("model off", Cloud, true)]
    [TestCase("model deleted", Cloud, true)]
    [TestCase("provider off", Cloud, true)]
    [TestCase("provider without its key", Cloud, true)]
    [TestCase("provider off with a key it does not take", Cloud, true)]
    [TestCase("provider deleted", Cloud, true)]
    [TestCase("model off", Local, false)]
    [TestCase("model deleted", Local, false)]
    [TestCase("provider off", Local, false)]
    [TestCase("provider deleted", Local, false)]
    public async Task Taking_the_local_model_of_a_task_away_needs_the_proof_when_an_internet_model_takes_its_place(
        string step, string standard, bool needsProof)
    {
        await SeedModelsAsync(standard, (WritingTask, "local-too"));
        const string provider = "local-too";

        await ShouldNeedProofAsync(needsProof, () => step switch
        {
            "model off" => PutAsync(ModelPath(LlmRoutes.ModelEnabled, provider), new { isEnabled = false }),
            "model deleted" => DeleteAsync(ModelPath(LlmRoutes.Model, provider)),
            "provider off" => PutAsync(ProviderPath(provider), new { isEnabled = false }),
            "provider without its key" => PutAsync(ProviderPath(provider), new { isEnabled = true, requiresApiKey = true, clearApiKey = true }),
            "provider off with a key it does not take" =>
                PutAsync(ProviderPath(provider), new { isEnabled = false, clearApiKey = true, apiKey = "none" }),
            _ => DeleteAsync(ProviderPath(provider)),
        });
    }

    [Test]
    public async Task Switching_an_internet_model_on_needs_the_proof_only_when_it_answers_then()
    {
        await SeedModelsAsync(Local, (WritingTask, Cloud));
        await ShouldSaveAsync(ModelPath(LlmRoutes.ModelEnabled, Cloud), new { isEnabled = false });
        await ShouldSaveAsync(ModelPath(LlmRoutes.ModelEnabled, OtherCloud), new { isEnabled = false });
        await ShouldSaveAsync(ModelPath(LlmRoutes.ModelEnabled, OtherCloud), new { isEnabled = true });

        await ShouldNeedProofAsync(true, () => PutAsync(ModelPath(LlmRoutes.ModelEnabled, Cloud), new { isEnabled = true }));
    }

    [Test]
    public async Task The_model_update_needs_the_proof_when_it_could_choose_an_internet_model()
    {
        await SeedModelsAsync(null);

        await ShouldRefuseAsync(await _app.PostAsync("/" + LlmRoutes.ModelSync, cookie: _cookie), KcFreshSignIn.HeaderValue);
        await ShouldRefuseAsync(await _app.PostAsync("/" + SyncPath(Cloud), cookie: _cookie), KcFreshSignIn.HeaderValue);
    }

    [TestCase(Cloud, "local-too", "local-too", true)]
    [TestCase(Local, Cloud, Cloud, true)]
    [TestCase(Local, Local, Cloud, false)]
    public async Task The_model_update_needs_the_proof_when_it_could_change_where_a_task_sends_its_texts(
        string standard, string chosen, string updated, bool needsProof)
    {
        await SeedModelsAsync(standard, (WritingTask, chosen));
        await WithAppAsync(async (context, _) =>
        {
            await context.Set<LlmModelSetting>().Where(row => row.ProviderId == updated)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.AddedBySync, true).SetProperty(row => row.IsEnabled, updated != Cloud));
            // Without its key the provider is passed over, so nothing leaves the test.
            if (!needsProof)
            {
                await context.Set<LlmProviderSetting>().Where(row => row.ProviderId == updated)
                    .ExecuteUpdateAsync(set => set.SetProperty(row => row.RequiresApiKey, true));
            }
        });

        using var answer = await _app.PostAsync("/" + SyncPath(updated), cookie: _cookie);

        answer.StatusCode.ShouldBe(needsProof ? HttpStatusCode.Forbidden : HttpStatusCode.OK, await answer.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Switching_speech_on_needs_the_proof_also_when_the_request_names_no_model()
    {
        await ProveAsync();
        await ShouldSaveAsync(
            SpeechRoutes.Settings,
            new { engine = "LocalStt", aiCorrection = false, recognitionModel = CloudSpeech.Id, recognitionHost = "cloud.test" });
        _time.Advance(TimeSpan.FromHours(1));
        await ShouldSaveAsync(SpeechRoutes.Settings, new { engine = "LocalStt", pauseMs = 900 });
        await ShouldSaveAsync(SpeechRoutes.Settings, new { engine = "None" });

        await ShouldRefuseAsync(await PutAsync(SpeechRoutes.Settings, new { engine = "LocalStt" }), KcFreshSignIn.HeaderValue);
        await ShouldRefuseAsync(
            await PutAsync(SpeechRoutes.Settings, new { engine = "LocalStt", recognitionModel = CloudSpeech.Id, recognitionHost = "cloud.test" }),
            KcFreshSignIn.HeaderValue);
    }

    [Test]
    public async Task Switching_speech_on_needs_the_proof_when_its_correction_runs_on_the_internet()
    {
        _correction.CloudService = new SpeechCloudService("Any");
        await ShouldSaveAsync(SpeechRoutes.Settings, new { engine = "None" });

        await ShouldRefuseAsync(await PutAsync(SpeechRoutes.Settings, new { engine = "LocalStt" }), KcFreshSignIn.HeaderValue);

        await ShouldSaveAsync(SpeechRoutes.Settings, new { engine = "LocalStt", aiCorrection = false });
    }

    [Test]
    public async Task Speech_switched_off_while_a_save_runs_needs_the_proof_to_go_out_again()
    {
        var cloud = new { engine = "LocalStt", recognitionModel = CloudSpeech.Id, recognitionHost = "cloud.test" };
        await ProveAsync();
        await ShouldSaveAsync(SpeechRoutes.Settings, cloud);
        _time.Advance(TimeSpan.FromHours(1));
        await ShouldSaveAsync(SpeechRoutes.Settings, cloud);
        await using var other = _app.App.Services.CreateAsyncScope();
        var settings = other.ServiceProvider.GetRequiredService<SignInFreshTestDbContext>().Set<SpeechSetting>();
        var consents = other.ServiceProvider.GetRequiredService<SharedSpeechConsentService>();
        _cloudSpeech.UsableListed = async () =>
        {
            _cloudSpeech.UsableListed = null;
            await settings.ExecuteUpdateAsync(set => set.SetProperty(row => row.Engine, SpeechEngine.None));
            (await consents.WithdrawAsync(
                new SpeechCloudQuestion(SpeechCloudKinds.Recognition, CloudSpeech.ServiceName, "cloud.test"), CancellationToken.None)).ShouldBeTrue();
        };

        await ShouldRefuseAsync(await PutAsync(SpeechRoutes.Settings, cloud), KcFreshSignIn.HeaderValue);

        (await settings.AsNoTracking().SingleAsync()).Engine.ShouldBe(SpeechEngine.None);
        (await consents.IsAllowedAsync(CloudSpeech.Id, CancellationToken.None)).ShouldBeFalse();
    }

    [Test]
    public async Task Two_saves_of_the_speech_settings_wait_for_each_other()
    {
        await ShouldSaveAsync(SpeechRoutes.Settings, new { engine = "LocalStt", aiCorrection = false });
        Task<HttpResponseMessage>? second = null;
        var waited = false;
        var decisions = 0;
        _cloudSpeech.UsableListed = async () =>
        {
            // The first decision only finds that the proof is needed; the second one stores.
            if (++decisions != 2)
            {
                return;
            }

            second = PutAsync(SpeechRoutes.Settings, new { engine = "None" });
            waited = await Task.WhenAny(second, Task.Delay(TimeSpan.FromMilliseconds(500))) != second;
        };
        await ProveAsync();

        await ShouldSaveAsync(
            SpeechRoutes.Settings, new { engine = "LocalStt", recognitionModel = CloudSpeech.Id, recognitionHost = "cloud.test" });

        waited.ShouldBeTrue();
        using var saved = await second!;
        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await WithAppAsync(async (context, _) => (await context.Set<SpeechSetting>().SingleAsync()).Engine.ShouldBe(SpeechEngine.None));
    }

    [Test]
    public async Task Without_the_house_the_steps_of_a_cloud_service_ask_for_a_fresh_sign_in_and_the_others_do_not()
    {
        await WithAppAsync(async (context, _) =>
        {
            await context.Set<OwnerAccount>().ExecuteUpdateAsync(set => set.SetProperty(owner => owner.SignInAtHouse, false));
            await context.SaveChangesAsync();
        });
        await SeedModelsAsync(Local, (WritingTask, "local-too"));

        await ShouldSaveAsync(ProviderPath(Cloud), new { isEnabled = false });
        await ShouldRefuseAsync(await PutAsync(ProviderPath(Cloud), new { isEnabled = true }), KcFreshSignIn.HeaderValue);
        await ShouldSaveAsync(ModelPath(LlmRoutes.ModelDefault, OtherCloud), new { });
        await ShouldSaveAsync(TaskPath(WritingTask), new { modelId = ModelOf(OtherCloud) });
        await ShouldRefuseAsync(
            await PutAsync(TaskPath(LlmTaskKeys.SpeechCorrection), new { modelId = ModelOf(OtherCloud) }), KcFreshSignIn.HeaderValue);
        await ShouldSaveAsync(ModelPath(LlmRoutes.ModelEnabled, "local-too"), new { isEnabled = false });
        await ShouldRefuseAsync(
            await PutAsync(
                SpeechRoutes.Settings, new { engine = "LocalStt", recognitionModel = CloudSpeech.Id, recognitionHost = "cloud.test" }),
            KcFreshSignIn.HeaderValue);
        await ShouldRefuseAsync(
            await _app.PostAsync(
                "/" + SpeechRoutes.CloudConsent, new { kind = "recognition", service = "Any", host = "other.test" }, _cookie),
            KcFreshSignIn.HeaderValue);
    }

    [TestCase("POST", LlmRoutes.Providers)]
    [TestCase("POST", McpClientRoutes.Connections)]
    [TestCase("PUT", McpClientRoutes.Endpoint)]
    [TestCase("PUT", McpClientRoutes.Token)]
    [TestCase("POST", DevicesRoutes.PairingCode)]
    public async Task The_house_is_asked_after_the_content_arrived(string method, string route)
    {
        await ProveAsync();
        var asked = new TaskCompletionSource();
        _wire.Before = _ => Task.FromResult(asked.TrySetResult());
        using var message = new HttpRequestMessage(new HttpMethod(method), "/" + route.Replace("{connectionId:guid}", AnyId, StringComparison.Ordinal))
        {
            Content = new LateBodyContent(
                new
                {
                    providerId = "late", providerName = "Late", baseUrl = CloudAddress, key = "late", name = "Late", token = "late-token-0123456789",
                    label = "Phone", scope = KcDevicesOptionsTests.ValidScope,
                },
                async () =>
                {
                    // Asked too early, the house still says yes here.
                    await Task.WhenAny(asked.Task, Task.Delay(TimeSpan.FromSeconds(1)));
                    await Task.Delay(TimeSpan.FromMilliseconds(300));
                    _time.Advance(TimeSpan.FromSeconds(1));
                    _sessions.SignedOutEverywhereUtc = Now();
                    _sessions.Living.Clear();
                }),
        };
        message.Headers.Add("Sec-Fetch-Site", "same-origin");
        message.Headers.Add(HeaderNames.Cookie, _cookie);

        using var refused = await _app.Client.SendAsync(message);

        refused.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, await refused.Content.ReadAsStringAsync());
    }

    private static string ModelOf(string providerId) => providerId + "-model";

    private static string ModelPath(string route, string providerId) =>
        route.Replace("{modelId}", ModelOf(providerId), StringComparison.Ordinal);

    private static string TaskPath(string task) => LlmRoutes.Task.Replace("{taskKey}", task, StringComparison.Ordinal);

    private static string SyncPath(string id) => LlmRoutes.ProviderModelSync.Replace("{providerId}", id, StringComparison.Ordinal);

    /// <summary>Every kind of provider, switched on, each with one model.</summary>
    /// <param name="standard">The provider whose model is the default; null for none</param>
    /// <param name="chosen">The tasks with a model of their own, by its provider</param>
    private Task SeedModelsAsync(string? standard, params (string Task, string Provider)[] chosen) => WithAppAsync(async (context, _) =>
    {
        foreach (var (id, address, shared) in new[]
        {
            (Local, LocalAddress, false), ("local-too", LocalAddress, false), (Cloud, CloudAddress, false), (OtherCloud, CloudAddress, false),
            (HouseCloud, CloudAddress, true), (HouseLocal, LocalAddress, true),
        })
        {
            var provider = Provider(id, address);
            provider.IsEnabled = true;
            provider.IsShared = shared;
            var model = new LlmModelSetting
            {
                Id = Guid.NewGuid(), ModelId = ModelOf(id), ModelName = id, ApiModelId = id, ProviderId = id, IsEnabled = true, IsDefault = id == standard,
            };
            context.AddRange(provider, model);
            context.AddRange(chosen.Where(choice => choice.Provider == id)
                .Select(choice => new LlmTaskModel { TaskKey = choice.Task, ModelSettingId = model.Id, UpdatedUtc = Now() }));
        }

        await context.SaveChangesAsync();
    });

    private async Task<string?> DefaultAsync()
    {
        string? id = null;
        await WithAppAsync(async (context, _) =>
            id = await context.Set<LlmModelSetting>().Where(row => row.IsDefault).Select(row => row.ModelId).SingleOrDefaultAsync());
        return id;
    }

    /// <summary>Sends a change, with the proof first when it is needed; it must be saved in the end.</summary>
    private async Task ShouldNeedProofAsync(bool needsProof, Func<Task<HttpResponseMessage>> change)
    {
        if (needsProof)
        {
            await ShouldRefuseAsync(await change(), KcFreshSignIn.HeaderValue);
            await ProveAsync();
        }

        using var saved = await change();
        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent, await saved.Content.ReadAsStringAsync());
    }

    private Task<HttpResponseMessage> DeleteAsync(string route) => _app.SendAsync(HttpMethod.Delete, "/" + route, cookie: _cookie);

    private static string ProviderPath(string id) => LlmRoutes.Provider.Replace("{providerId}", id, StringComparison.Ordinal);

    private static LlmProviderSetting Provider(string id, string address) => new()
    {
        Id = Guid.NewGuid(), ProviderId = id, ProviderName = id, BaseUrl = address, IsEnabled = false,
    };

    private Task<HttpResponseMessage> PutAsync(string route, object body) => _app.SendAsync(HttpMethod.Put, "/" + route, body, _cookie);

    private async Task ShouldSaveAsync(string route, object body)
    {
        using var saved = await PutAsync(route, body);
        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent, await saved.Content.ReadAsStringAsync());
    }

    private static async Task ShouldRefuseAsync(HttpResponseMessage response, string value)
    {
        using (response)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, await response.Content.ReadAsStringAsync());
            response.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([value]);
        }
    }

    private Task<HttpResponseMessage> CreateTokenAsync(string? cookie = null) =>
        _app.PostAsync("/" + McpRoutes.Tokens, new { label = "Editor", confirmed = true }, cookie ?? _cookie);

    private Task<HttpResponseMessage> DisconnectAsync() => _app.SendAsync(HttpMethod.Delete, "/" + AppLinkRoutes.Source, cookie: _cookie);

    private async Task<string> SignInAsync()
    {
        var attempt = await StartAsync(SignInRoutes.Start, null);
        using var message = new HttpRequestMessage(HttpMethod.Post, SignInRoutes.Approve)
        {
            Content = JsonContent.Create(new { request = attempt.Request, way = "browser" }),
        };
        message.Headers.Add(FakeSignInSessions.Header, HouseSession);
        using var approved = await _house.GetTestClient().SendAsync(message);
        var release = (await approved.Content.ReadFromJsonAsync<SignInApproveAnswer>())!.Release!;
        using var finished = await _app.PostAsync("/" + SignInRoutes.Finish, new { attemptId = attempt.AttemptId, release }, attempt.Cookie);
        finished.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return AuthTestHost.SessionCookie(finished);
    }

    private async Task<(SignInAttemptAnswer Attempt, string Release)> ApprovedProofAsync()
    {
        var attempt = await StartAsync(SignInRoutes.FreshStart, _cookie);
        await using var scope = _house.Services.CreateAsyncScope();
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        http.Request.Headers[FakeSignInSessions.Header] = HouseSession;
        var answer = await scope.ServiceProvider.GetRequiredService<SignInFreshProofService>()
            .ApproveAsync(http, new SignInApproveInput { Request = attempt.Request, Way = "browser" }, CancellationToken.None);
        return (attempt, answer.Release.ShouldNotBeNull());
    }

    private Task<HttpResponseMessage> FinishAsync(SignInAttemptAnswer attempt, string release, string cookie) => _app.PostAsync(
        "/" + SignInRoutes.Finish, new { attemptId = attempt.AttemptId, release }, cookie + "; " + attempt.Cookie);

    private async Task ProveAsync()
    {
        var (attempt, release) = await ApprovedProofAsync();
        using var finished = await FinishAsync(attempt, release, _cookie);
        finished.StatusCode.ShouldBe(HttpStatusCode.OK, await finished.Content.ReadAsStringAsync());
    }

    private async Task<SignInAttemptAnswer> StartAsync(string route, string? cookie)
    {
        using var response = await _app.PostAsync("/" + route, cookie: cookie);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var answer = (await response.Content.ReadFromJsonAsync<SignInStartAnswer>())!;
        return new SignInAttemptAnswer(
            answer.AttemptId, answer.Request, response.Headers.GetValues(HeaderNames.SetCookie).Single().Split(';')[0], answer.HousePage);
    }

    private async Task<string> RefusedStartAsync()
    {
        using var response = await _app.PostAsync("/" + SignInRoutes.FreshStart, cookie: _cookie);
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        return (await response.Content.ReadFromJsonAsync<SignInRefusal>())!.Reason;
    }

    // Set on the running house: at its start the setting needs the library's sign-in, which this house does without.
    private void OfferProof(bool offered) =>
        _house.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.AppLink.FreshProofEnabled = offered;

    private async Task<int> ActiveSessionsAsync()
    {
        var count = 0;
        await WithAppAsync(async (context, _) => count = await context.Set<OwnerSession>().CountAsync(session => session.RevokedUtc == null));
        return count;
    }

    private Task ConnectAsync() => WithAppAsync(async (context, services) =>
    {
        await services.GetRequiredService<IOwnerAccountRepository>().MarkSignInAtHouseAsync(Now());
        var protector = services.GetRequiredService<AppLinkSecretProtector>();
        context.Add(new AppLinkSource
        {
            Id = AppLinkSource.SingleId, LinkId = _link.Id, SourceAddress = "http://localhost/", SourceName = "House",
            ProtectedToken = protector.Protect(Encoding.UTF8.GetBytes(_link.Token)), ProtectedLinkKey = protector.Protect(_link.Key),
            State = AppLinkLinkState.Active,
        });
        await context.SaveChangesAsync();
    });

    private async Task WithAppAsync(Func<SignInFreshTestDbContext, IServiceProvider, Task> action)
    {
        await using var scope = _app.App.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<SignInFreshTestDbContext>(), scope.ServiceProvider);
    }

    private DateTime Now() => _time.GetUtcNow().UtcDateTime;

    private Task<AuthTestHost> StartAppAsync() =>
        AuthTestHost.StartAsync<SignInFreshTestDbContext>(
            time: _time,
            common: options =>
            {
                options.AppLink.ReturnOrigin = "http://127.0.0.1:5100";
                options.Llm.Enabled = true;
                options.Llm.SecretPurpose = "tests.llm.v1";
                options.Llm.Tasks =
                    [new KcLlmTask(WritingTask, "label"), new KcLlmTask(LlmTaskKeys.SpeechCorrection, "label", FallbackToDefault: false)];
                options.AppLink.LinkedEnabled = true;
                options.AppLink.SecretPurpose = "tests.app-link.v1";
                options.AppLink.AppName = AppLinkLinkedHost.AppName;
                options.AppLink.CheckInterval = TimeSpan.FromDays(30);
                options.Auth.FreshSignInForMcpTokens = true;
                options.Mcp.Enabled = true;
                KcMcpOptionsTests.Valid(options.Mcp);
                options.McpClient.Enabled = true;
                KcMcpClientOptionsTests.Valid(options.McpClient);
                options.Speech.Enabled = true;
                options.Speech.SettingsOnly = true;
                options.Devices.Enabled = true;
                KcDevicesOptionsTests.Valid(options.Devices);
                options.Devices.Scopes = [KcDevicesOptionsTests.ValidScope];
            },
            services: services =>
            {
                services.AddOptions<HttpClientFactoryOptions>(AppLinkHttpClientNames.SourceOfThisServer)
                    .PostConfigure<AppLinkThisMachineDialer>((options, dialer) =>
                    {
                        options.HandlerLifetime = Timeout.InfiniteTimeSpan;
                        options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = new ThisMachineStandIn(dialer, _wire));
                    });
                services.PostConfigure<HttpClientFactoryOptions>(AppLinkHttpClientNames.Source, options =>
                {
                    options.HandlerLifetime = Timeout.InfiniteTimeSpan;
                    options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = _wire);
                });
                services.ConfigureHttpJsonOptions(json => json.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
                _afterRead = new AfterReadInterceptor();
                services.ConfigureDbContext<SignInFreshTestDbContext>(options => options.AddInterceptors(_afterRead));
                _cloudSpeech = new FakeCloudSpeechProviderSource(CloudSpeech.ProviderId) { Handler = new HttpClientHandler() };
                services.AddSingleton<ICloudSpeechProviderSource>(_cloudSpeech);
                var correction = Substitute.For<ISpeechCorrectionModelResolver>();
                correction.ResolveAsync(Arg.Any<CancellationToken>()).Returns(_correction);
                services.AddSingleton(correction);
                services.AddCogiArtCommonSignInLinked<SignInFreshTestDbContext>();
                services.AddSingleton<AppLinkNameResolver>(new FixedNameResolver());
            },
            map: app =>
            {
                app.MapCogiArtCommonSignInLinked((_, _) => { });
                app.MapCogiArtCommonMcp(KcAuthOptions.DefaultSchemeName, (_, _) => { });
                app.MapCogiArtCommonDevices();
                app.MapCogiArtCommonMcpClient();
                app.MapCogiArtCommonLlm((endpoint, _) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName));
                app.MapCogiArtCommonSpeech((endpoint, _) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName));
                app.MapCogiArtCommonAppLinkLinked(KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, (_, _) => { });
            });
}
