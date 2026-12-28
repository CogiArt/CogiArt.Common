// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>The switcher's list: what the source tells which link, and what the linked app passes on to which session.</summary>
[TestFixture]
[Category("Integration")]
public sealed class SignInAppsTests
{
    private const string HouseEntry = "{\"name\":\"Example Source\",\"role\":\"house\",\"origin\":\"https://source.example.com\"}";
    private const string LocalSource = "http://127.0.0.1:5000/";
    private const string Empty = "{\"apps\":[]}";
    private const string Framed = "framed";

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
        _house = await SignInProofHouse.StartAsync(_time, _logs, fromThisServer: true);
        _link = await SignInTestLink.CreateAsync(_house.Host.App);
        await ChangeAsync(_link.Id, "Asking app", "https://asking.example.com");
        _wire = new SwitchableSourceHandler(_house.Host.App.GetTestServer().CreateHandler());
        _app = new FakeAppSessions { TakesProofOfHouse = true };
        _linked = await StartLinkedAsync();
        await ConnectAsync();
        _app.Now = _time.GetUtcNow().UtcDateTime;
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
    public async Task A_full_session_gets_name_role_and_origin_of_the_others_and_the_source_last()
    {
        await AddAsync("Writer", "https://writer.example.com");
        await AddAsync("Another", "https://another.example.com:8443");
        Roles["WRITER"] = "write";

        using var response = await GetAsync(_session);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        (await response.Content.ReadAsStringAsync()).ShouldBe(
            "{\"apps\":[{\"name\":\"Another\",\"role\":null,\"origin\":\"https://another.example.com:8443\"},"
            + "{\"name\":\"Writer\",\"role\":\"write\",\"origin\":\"https://writer.example.com\"}," + HouseEntry + "]}");
    }

    [Test]
    [Property(Framed, true)]
    public async Task With_a_frame_around_the_app_its_own_first_address_of_it_is_named_with_the_source()
    {
        await AddAsync("Writer", "https://writer.example.com");

        (await TextAsync()).ShouldEndWith(HouseEntry + "],\"frame\":\"https://frame.example.com\"}");
    }

    [Test]
    public async Task A_frame_the_source_speaks_of_is_never_passed_on()
    {
        AnswerInstead(new { apps = Array.Empty<object>(), frame = "https://elsewhere.example.com" });

        (await TextAsync()).ShouldBe("{\"apps\":[" + HouseEntry + "]}");
    }

    [Test]
    public async Task Without_a_session_or_with_a_restricted_one_nothing_is_told_and_nothing_asked()
    {
        await AddAsync("Writer", "https://writer.example.com");
        using var filled = await GetAsync(_session);
        filled.StatusCode.ShouldBe(HttpStatusCode.OK);
        _time.Advance(SignInAppsCache.Lifetime);
        _app.Now = _time.GetUtcNow().UtcDateTime;
        var calls = 0;
        _wire.Before = _ => Task.FromResult(++calls);

        using var anonymous = await GetAsync(null);
        _app.Restricted.Add(_session);
        using var restricted = await GetAsync(_session);

        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        restricted.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await anonymous.Content.ReadAsStringAsync() + await restricted.Content.ReadAsStringAsync()).ShouldNotContain("example.com");
        calls.ShouldBe(0);
    }

    [Test]
    public async Task A_session_of_an_app_that_does_not_sign_in_at_the_source_gets_an_empty_list()
    {
        _app.TakesProofOfHouse = false;

        (await TextAsync()).ShouldBe(Empty);
    }

    [TestCase("http://writer.example.com")]
    [TestCase("http://127.0.0.1:5100")]
    [TestCase("http://localhost:5100")]
    [TestCase("https://writer.example.com/path")]
    [TestCase("https://user:word@writer.example.com")]
    [TestCase("https://writer.example.com?a=b")]
    [TestCase("https://writer.example.com#a")]
    [TestCase("javascript:alert(1)")]
    [TestCase(null)]
    public async Task Only_a_clean_https_origin_leaves_the_source_and_enters_the_app(string? origin)
    {
        await AddAsync("Writer", origin);
        (await AskSourceAsync()).Apps.ShouldBeEmpty();

        AnswerInstead(new { apps = new[] { new { name = "Writer", role = "write", origin } } });

        (await TextAsync()).ShouldBe("{\"apps\":[" + HouseEntry + "]}");
    }

    [Test]
    public async Task A_source_on_http_on_this_computer_names_apps_that_run_the_same_way()
    {
        await AddAsync("Writer", "http://127.0.0.1:5100");
        await AddAsync("Elsewhere", "http://writer.example.com");
        SourceOptions.AppLink.SourceAddress = LocalSource;
        await UseLocalSourceAsync();

        (await TextAsync()).ShouldBe("{\"apps\":[{\"name\":\"Writer\",\"role\":null,\"origin\":\"http://127.0.0.1:5100\"},"
            + "{\"name\":\"Example Source\",\"role\":\"house\",\"origin\":\"http://127.0.0.1:5000\"}]}");
    }

    [Test]
    public async Task The_source_decides_by_its_configuration_and_never_by_the_request()
    {
        await AddAsync("Writer", "http://127.0.0.1:5100");

        (await AskSourceAsync("127.0.0.1:5000")).Apps.ShouldBeEmpty();

        SourceOptions.AppLink.SourceAddress = LocalSource;
        (await AskSourceAsync()).Apps.Count.ShouldBe(1);

        SourceOptions.Hosting.Mode = KcHostingMode.Server;
        (await AskSourceAsync("127.0.0.1:5000")).Apps.ShouldBeEmpty();
    }

    [Test]
    public async Task An_app_linked_over_https_takes_no_http_origin_and_one_linked_locally_none_of_another_computer()
    {
        AnswerInstead(new { apps = new[] { new { name = "Writer", role = "write", origin = "http://127.0.0.1:5100" } } });
        (await TextAsync()).ShouldBe("{\"apps\":[" + HouseEntry + "]}");

        _time.Advance(SignInAppsCache.Lifetime);
        _app.Now = _time.GetUtcNow().UtcDateTime;
        await UseLocalSourceAsync();
        AnswerInstead(new { apps = new[] { new { name = "Writer", role = "write", origin = "http://writer.example.com" } } });
        (await TextAsync()).ShouldNotContain("Writer");
    }

    [Test]
    public async Task Only_living_links_with_the_sign_in_right_are_named()
    {
        await AddAsync("Ended", "https://ended.example.com", state: AppLinkClientState.Revoked);
        await AddAsync("Waiting", "https://waiting.example.com", state: AppLinkClientState.Waiting);
        await AddAsync("No sign-in", "https://settings.example.com", "ai-providers,profile");
        await AddAsync("Writer", "https://writer.example.com");

        (await AskSourceAsync()).Apps.Select(app => app.Name).ShouldBe(["Writer"]);
    }

    [Test]
    public async Task A_link_without_the_right_or_an_ended_one_is_told_nothing()
    {
        await AddAsync("Writer", "https://writer.example.com");
        await _house.UseAsync((context, _) => context.Set<AppLinkClient>().Where(row => row.Id == _link.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.AllowedSections, "ai-providers,apps")));
        var refused = await SourceAnswerAsync();
        (refused.State, refused.Content).ShouldBe((AppLinkAnswerStates.NotGranted, null));
        (await TextAsync()).ShouldBe(Empty);

        await _house.UseAsync((context, _) => context.Set<AppLinkClient>().Where(row => row.Id == _link.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.State, AppLinkClientState.Revoked)));
        var ended = await SourceAnswerAsync();
        (ended.State, ended.Content).ShouldBe((AppLinkAnswerStates.Revoked, null));
    }

    [TestCase(null, false)]
    [TestCase(null, true)]
    [TestCase("http://127.0.0.1:5200", false)]
    [TestCase("http://127.0.0.1:5200", true)]
    [TestCase("https://asking.example.com/path", false)]
    public async Task A_link_that_would_not_be_listed_itself_is_told_nothing(string? origin, bool pairedByRoot)
    {
        await AddAsync("Writer", "https://writer.example.com");
        await _house.UseAsync((context, _) => context.Set<AppLinkClient>().Where(row => row.Id == _link.Id).ExecuteUpdateAsync(
            set => set.SetProperty(row => row.ReturnOrigin, origin).SetProperty(row => row.PairedByRoot, pairedByRoot)));

        var answer = await SourceAnswerAsync();

        (answer.State, answer.Content).ShouldBe((AppLinkAnswerStates.NotGranted, null));
        (await TextAsync()).ShouldBe(Empty);
    }

    [Test]
    public async Task The_source_route_takes_the_link_token_only()
    {
        using var without = await _house.Host.Client.GetAsync(AppLinkRoutes.AppsSection);
        using var request = new HttpRequestMessage(HttpMethod.Get, AppLinkRoutes.AppsSection);
        request.Headers.Add(HeaderNames.Cookie, _house.Cookie);
        using var owner = await _house.Host.Client.SendAsync(request);

        without.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        owner.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task The_source_shows_its_own_owner_every_connected_app()
    {
        await AddAsync("Writer", "https://writer.example.com");
        await AddAsync("Ended", "https://ended.example.com", state: AppLinkClientState.Revoked);
        await AddAsync("No sign-in", "https://settings.example.com", "ai-providers,profile");
        await AddAsync("On http", "http://127.0.0.1:5100");
        Roles["Writer"] = "write";

        using var response = await OwnerAnswerAsync(_house.Cookie);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        (await response.Content.ReadAsStringAsync()).ShouldBe(
            "{\"apps\":[{\"name\":\"Asking app\",\"role\":null,\"origin\":\"https://asking.example.com\"},"
            + "{\"name\":\"Writer\",\"role\":\"write\",\"origin\":\"https://writer.example.com\"}]}");
    }

    [Test]
    public async Task The_source_shows_them_to_a_full_session_only()
    {
        using var anonymous = await OwnerAnswerAsync(null);
        using var link = new HttpRequestMessage(HttpMethod.Get, AppLinkRoutes.ClientApps);
        link.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _link.Token);
        using var token = await _house.Host.Client.SendAsync(link);
        await _house.RestrictSessionsAsync();
        using var restricted = await OwnerAnswerAsync(_house.Cookie);

        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        token.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        restricted.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await restricted.Content.ReadAsStringAsync()).ShouldNotContain("example.com");
    }

    [TestCase(HttpStatusCode.NotFound)]
    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.OK)]
    public async Task An_older_source_or_an_answer_that_does_not_open_gives_an_empty_list_and_is_not_asked_again_at_once(HttpStatusCode status)
    {
        var calls = 0;
        _wire.Instead = _ =>
        {
            calls++;
            return new HttpResponseMessage(status) { Content = new StringContent("{}") };
        };

        (await TextAsync()).ShouldBe(Empty);
        (await TextAsync()).ShouldBe(Empty);

        calls.ShouldBe(1);
    }

    [Test]
    public async Task A_source_that_cannot_be_reached_gives_an_empty_list()
    {
        _wire.Instead = _ => throw new HttpRequestException("off");

        (await TextAsync()).ShouldBe(Empty);
    }

    [TestCase("null")]
    [TestCase("{\"apps\":null}")]
    [TestCase("{\"apps\":[null,{}]}")]
    [TestCase("[1]")]
    [TestCase("no json")]
    public async Task Content_of_another_form_never_fails_the_page(string content)
    {
        AnswerInstead(Encoding.UTF8.GetBytes(content));

        var answer = await TextAsync();

        answer.ShouldBeOneOf(Empty, "{\"apps\":[" + HouseEntry + "]}");
    }

    [Test]
    public async Task Without_a_link_nothing_is_asked()
    {
        await using (var scope = _linked.App.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<SignInOnlyTestDbContext>().Set<AppLinkSource>().ExecuteDeleteAsync();
        }

        (await TextAsync()).ShouldBe(Empty);
    }

    [Test]
    public async Task The_answer_is_kept_for_a_minute()
    {
        await TextAsync();
        await AddAsync("Writer", "https://writer.example.com");

        (await TextAsync()).ShouldNotContain("Writer");
        _time.Advance(SignInAppsCache.Lifetime);
        _app.Now = _time.GetUtcNow().UtcDateTime;

        (await TextAsync()).ShouldContain("Writer");
    }

    [Test]
    public async Task A_link_that_ended_here_shows_nothing_at_once_and_a_new_one_asks_again()
    {
        await AddAsync("Writer", "https://writer.example.com");
        (await TextAsync()).ShouldContain("Writer");
        await using (var scope = _linked.App.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<SignInOnlyTestDbContext>().Set<AppLinkSource>().ExecuteDeleteAsync();
        }

        (await TextAsync()).ShouldBe(Empty);

        _link = await SignInTestLink.CreateAsync(_house.Host.App);
        await ChangeAsync(_link.Id, "Asking app", "https://asking.example.com");
        await AddAsync("Reader", "https://reader.example.com");
        await ConnectAsync();
        await _house.UseAsync((context, _) => context.Set<AppLinkClient>().Where(row => row.Label == "Writer").ExecuteDeleteAsync());
        var again = await TextAsync();
        again.ShouldContain("Reader");
        again.ShouldNotContain("Writer");
    }

    [Test]
    public async Task What_the_source_says_is_cleaned_again_and_the_source_cannot_be_imitated()
    {
        AnswerInstead(new
        {
            apps = new object[]
            {
                new { name = "Wri\u202Eter\n", role = "house", origin = "https://writer.example.com" },
                new { name = "Twice", role = "write", origin = "https://writer.example.com" },
                new { name = "Markup", role = "\"><b>", origin = "https://markup.example.com" },
                new { name = "Same as source", role = "write", origin = "https://source.example.com" },
                new { name = " ", role = "write", origin = "https://nameless.example.com" },
            },
        });

        var list = (await (await GetAsync(_session)).Content.ReadFromJsonAsync<SignInAppList>())!;

        list.Apps.ShouldBe(
        [
            new SignInAppEntry("Writer", null, "https://writer.example.com"),
            new SignInAppEntry("Markup", null, "https://markup.example.com"),
            new SignInAppEntry("Example Source", "house", "https://source.example.com"),
        ]);
    }

    [Test]
    public async Task Nothing_of_the_request_reaches_the_source_or_the_answer()
    {
        var asked = new List<string>();
        _wire.Before = message =>
        {
            asked.Add(message.RequestUri!.ToString());
            return Task.CompletedTask;
        };
        using var response = await GetAsync(_session, "?origin=https://evil.example.com&section=profile");

        asked.ShouldBe(["https://source.example.com/api/app-link/sections/apps"]);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("evil");
    }

    [Test]
    public async Task The_other_apps_reach_no_log_line()
    {
        await AddAsync("Writer", "https://writer.example.com");
        (await TextAsync()).ShouldContain("writer.example.com");

        SecretLeakScan.FindLeak([], [("origin", "writer.example.com")], [], _logs.Entries).ShouldBeNull();
    }

    private Task<HttpResponseMessage> OwnerAnswerAsync(string? cookie) =>
        _house.Host.GetAsync("/" + AppLinkRoutes.ClientApps, cookie);

    private CogiArtCommonOptions SourceOptions => _house.Host.App.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;

    private IDictionary<string, string> Roles => SourceOptions.AppLink.AppRoles;

    private async Task UseLocalSourceAsync()
    {
        await using var scope = _linked.App.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SignInOnlyTestDbContext>().Set<AppLinkSource>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.SourceAddress, LocalSource));
    }

    private async Task<string> TextAsync()
    {
        using var response = await GetAsync(_session);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadAsStringAsync();
    }

    private Task<HttpResponseMessage> GetAsync(Guid? session, string query = "")
    {
        var message = new HttpRequestMessage(HttpMethod.Get, SignInRoutes.Apps + query);
        if (session is { } id)
        {
            message.Headers.Add(HeaderNames.Cookie, $"{FakeAppSessions.Cookie}={id}");
        }

        return _linked.Client.SendAsync(message);
    }

    private async Task AddAsync(
        string name, string? origin, string sections = "ai-providers,sign-in", AppLinkClientState state = AppLinkClientState.Active)
    {
        var link = await SignInTestLink.CreateAsync(_house.Host.App, sections, state);
        await ChangeAsync(link.Id, name, origin);
    }

    private Task ChangeAsync(Guid id, string name, string? origin) =>
        _house.UseAsync((context, _) => context.Set<AppLinkClient>().Where(row => row.Id == id).ExecuteUpdateAsync(
            set => set.SetProperty(row => row.Label, name).SetProperty(row => row.ReturnOrigin, origin)));

    private async Task<SignInAppList> AskSourceAsync(string? host = null) =>
        JsonSerializer.Deserialize<SignInAppList>((await SourceAnswerAsync(host)).Content!, AppLinkJson.Options)!;

    private async Task<AppLinkSharedAnswer> SourceAnswerAsync(string? host = null)
    {
        var number = SignInTestLink.Number();
        using var request = new HttpRequestMessage(HttpMethod.Get, AppLinkRoutes.AppsSection);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _link.Token);
        request.Headers.Add(AppLinkRoutes.RequestNumberHeader, Base64Url.EncodeToString(number));
        request.Headers.Host = host;
        using var response = await _house.Host.Client.SendAsync(request);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var body = (await response.Content.ReadFromJsonAsync<AppLinkSealedResponse>())!;
        var plain = AppLinkCrypto.Open(
            AppLinkCrypto.SectionKey(_link.Key, number),
            new AppLinkSealed(Base64Url.DecodeFromChars(body.Nonce), Base64Url.DecodeFromChars(body.Cipher), Base64Url.DecodeFromChars(body.Tag)),
            AppLinkCrypto.SectionData(_link.Id, AppLinkProtocol.AppsSection, number));
        return JsonSerializer.Deserialize<AppLinkSharedAnswer>(plain!, AppLinkJson.Options)!;
    }

    private void AnswerInstead(object content) =>
        AnswerInstead(JsonSerializer.SerializeToUtf8Bytes(content, AppLinkJson.Options));

    private void AnswerInstead(byte[] content) => _wire.Instead = request =>
    {
        var number = Base64Url.DecodeFromChars(request.Headers.GetValues(AppLinkRoutes.RequestNumberHeader).Single());
        var answer = new AppLinkSharedAnswer { State = AppLinkAnswerStates.Content, Content = content };
        var body = AppLinkSealedResponse.From(AppLinkCrypto.Seal(
            AppLinkCrypto.SectionKey(_link.Key, number), JsonSerializer.SerializeToUtf8Bytes(answer, AppLinkJson.Options),
            AppLinkCrypto.SectionData(_link.Id, AppLinkProtocol.AppsSection, number)));
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(body, options: AppLinkJson.Options) };
    };

    private Task<AuthTestHost> StartLinkedAsync() =>
        AuthTestHost.StartAsync<SignInOnlyTestDbContext>(
            time: _time, logs: _logs,
            common: options =>
            {
                options.AppLink.SignInOnlyEnabled = true;
                options.AppLink.SecretPurpose = "tests.app-link.v1";
                options.AppLink.AppName = LinkedAppProbe.AppName;
                options.AppLink.ReturnOrigin = "https://asking.example.com";
                if (TestContext.CurrentContext.Test.Properties.ContainsKey(Framed))
                {
                    options.Hosting.FrameOrigins = ["https://Frame.example.com:443", "https://second.example.com"];
                }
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
            map: host => host.MapCogiArtCommonSignInOnly((_, _) => { }));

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
