// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Llm.Settings;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.AppLink.SignIn.Source;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Net.Http.Headers;
using CogiArt.Common.Api.Auth.Throttle;
using Shouldly;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Devices;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.Devices.Store;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Devices.Endpoints;
using CogiArt.Common.Api.Devices;
using CogiArt.Common.Api.Auth;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>A linked app and its source, both in process, on one manual clock.</summary>
[TestFixture]
[Category("Integration")]
public sealed class SignInLinkedTests
{
    private const string SourceSession = "session-1";
    private const string OtherSecret = "written-by-another-process";
    private const string SourceAddress = "http://localhost/";

    private ManualTimeProvider _time = null!;
    private FakeSignInSessions _sessions = null!;
    private LogCapture _logs = null!;
    private WebApplication _source = null!;
    private SignInTestLink _link = null!;
    private SwitchableSourceHandler _wire = null!;
    private AuthTestHost _linked = null!;
    private string _ownCookie = string.Empty;
    private readonly FixedNameResolver _names = new();
    private readonly SourceSaveInterceptor _linkSave = new();
    private readonly RunSqlBeforeSaveInterceptor _ownerInput = new();
    private FakeSharedProviders _providers = null!;
    private FakeSecurityNotices _notices = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _ownerInput.Sql = null;
        _providers = new FakeSharedProviders();
        _notices = new FakeSecurityNotices();
        _time = new ManualTimeProvider(DateTimeOffset.UtcNow);
        _sessions = new FakeSignInSessions();
        SourceLives(TimeSpan.FromDays(6));
        _logs = new LogCapture();
        _source = await AppLinkSourceHost.StartAsync(
            _providers, _logs, _time,
            services: services =>
            {
                services.AddDbContext<SignInSourceTestDbContext>(options =>
                    options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
                services.AddSingleton<ISignInSourceSessions>(_sessions);
                services.AddScoped(provider =>
                    new SignInSourceTestDbContextAccessor(provider.GetRequiredService<SignInSourceTestDbContext>()));
                services.AddCogiArtCommonSignInSource<SignInSourceTestDbContext>();
                // A link paired by root answers only this server.
                services.AddSingleton<IStartupFilter, LoopbackConnectionFilter>();
            },
            map: app =>
            {
                app.MapCogiArtCommonAppLinkSource(
                    TestOwnerAuthenticationHandler.SchemeName, KcAppLinkFreshSignIn.Policy(AppLinkTestSignIn.FreshPolicy), (_, _) => { });
                app.MapCogiArtCommonSignInSource((_, _) => { });
            });
        _link = await SignInTestLink.CreateAsync(_source);
        _wire = new SwitchableSourceHandler(_source.GetTestServer().CreateHandler());
        _names.Address = IPAddress.Loopback;
        _linked = await StartLinkedAsync(atHouseOnServer: false);
        _ownCookie = await _linked.SetUpOwnerAsync();
        await ConnectAsync();
    }

    // A test that restarts the app and reads what it protected before turns serverKeyRing off: that ring is new with every host.
    private Task<AuthTestHost> StartLinkedAsync(bool atHouseOnServer, bool serverKeyRing = true) =>
        AuthTestHost.StartAsync<SignInLinkedTestDbContext>(
            auth => auth.SignInAtHouse = atHouseOnServer,
            time: _time, logs: _logs, serverMode: atHouseOnServer, serverKeyRing: serverKeyRing,
            common: options =>
            {
                options.AppLink.ReturnOrigin = atHouseOnServer ? null : "http://127.0.0.1:5100";
                if (atHouseOnServer)
                {
                    options.Hosting.Mode = KcHostingMode.Server;
                    options.Hosting.PublicOrigin = "https://app.example.test";
                    options.Auth.SetupCodeFile = Path.Combine(Path.GetTempPath(), "kc-house-" + Guid.NewGuid().ToString("N"), "code.txt");
                }

                options.Llm.Enabled = true;
                options.Llm.SecretPurpose = "tests.llm.v1";
                options.AppLink.LinkedEnabled = true;
                options.AppLink.SecretPurpose = "tests.app-link.v1";
                options.AppLink.AppName = AppLinkLinkedHost.AppName;
                options.AppLink.CheckInterval = TimeSpan.FromDays(30);
                options.Mcp.Enabled = true;
                KcMcpOptionsTests.Valid(options.Mcp);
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
                services.AddCogiArtCommonSignInLinked<SignInLinkedTestDbContext>();
                services.ConfigureDbContext<SignInLinkedTestDbContext>(options => options.AddInterceptors(_linkSave, _ownerInput));
                services.AddSingleton<AppLinkNameResolver>(_names);
                services.AddSingleton<IOwnerSecurityNotices>(_notices);
            },
            map: app =>
            {
                app.MapCogiArtCommonSignInLinked((_, _) => { });
                app.MapCogiArtCommonMcp(KcAuthOptions.DefaultSchemeName, (_, _) => { });
                app.MapCogiArtCommonDevices();
                app.MapCogiArtCommonAppLinkLinked(KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, (_, _) => { });
            });

    [TearDown]
    public async Task TearDown()
    {
        await _linked.DisposeAsync();
        await _source.DisposeAsync();
        _wire.Dispose();
    }

    [Test]
    public async Task On_a_server_an_owner_from_the_house_signs_in_with_no_password_anywhere()
    {
        await _linked.DisposeAsync();
        _linked = await StartLinkedAsync(atHouseOnServer: true, serverKeyRing: false);
        await WithLinkedAsync(async (context, services) =>
        {
            await context.Set<OwnerSession>().ExecuteDeleteAsync();
            await context.Set<OwnerAccount>().ExecuteDeleteAsync();
            await services.GetRequiredService<IOwnerAccountRepository>().MarkSignInAtHouseAsync(_time.GetUtcNow().UtcDateTime);
            await context.Set<AppLinkSource>()
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.SameServerLinkId, row => row.LinkId)
                    // In the server mode the source is reached by https only.
                    .SetProperty(row => row.SourceAddress, row => row.SourceAddress.Replace("http://", "https://")));
        });

        var cookie = await SignInAsync();

        (await IsSignedInAsync(cookie)).ShouldBeTrue();
        (await SignedInViaAsync(cookie)).ShouldBe("Source");
        using var login = await _linked.PostAsync("/api/session/login", new { password = AuthTestHost.Password });
        login.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        using var password = await _linked.PostAsync(
            "/api/session/password", new { currentPassword = AuthTestHost.Password, newPassword = "another long password" }, cookie);
        password.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.NotFromHereValue]);
        using var disconnect = await _linked.SendAsync(HttpMethod.Delete, "/" + AppLinkRoutes.Source, cookie: cookie);
        disconnect.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.HeaderValue]);
    }

    [Test]
    public async Task Pairing_by_root_marks_the_owner_ends_every_session_and_the_house_signs_in()
    {
        await _linked.DisposeAsync();
        _linked = await StartLinkedAsync(atHouseOnServer: true);
        var offered = new StringWriter();
        var messages = new StringWriter();
        (await KcPairingCommandLine.RunAsync(
            _source.Services, [KcPairingCommandLine.OfferSwitch, AppLinkLinkedHost.AppName, KcPairingCommandLine.ReturnOriginSwitch, "https://app.example.test"],
            TextReader.Null, offered, messages, inputIsRedirected: false, outputIsPipe: true))
            .ShouldBe(KcPairingCommandLine.SucceededExitCode, messages.ToString());
        messages.ToString().ShouldNotContain(offered.ToString().Trim()[AppLinkPairingCodeLine.Mark.Length..]);

        (await KcPairingCommandLine.RunAsync(
            _linked.App.Services, [KcPairingCommandLine.LinkSwitch], new StringReader("a log line\n" + offered),
            TextWriter.Null, messages, inputIsRedirected: true, outputIsPipe: false))
            .ShouldBe(KcPairingCommandLine.SucceededExitCode, messages.ToString());

        await WithLinkedAsync(async context =>
        {
            var source = await context.Set<AppLinkSource>().AsNoTracking().SingleAsync();
            source.State.ShouldBe(AppLinkLinkState.Active);
            source.SameServerLinkId.ShouldBe(source.LinkId);
            source.LinkId.ShouldNotBe(_link.Id);
            (await context.Set<OwnerAccount>().AsNoTracking().SingleAsync()).SignInAtHouse.ShouldBe(true);
        });
        await WithLinkedAsync(async context =>
            (await context.Set<OwnerSession>().AsNoTracking().CountAsync(session => session.RevokedUtc == null)).ShouldBe(0));

        var cookie = await SignInAsync();

        (await SignedInViaAsync(cookie)).ShouldBe("Source");
        using var connect = await _linked.PostAsync("/" + AppLinkRoutes.Source, new { code = "x" }, cookie);
        connect.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.HeaderValue]);

        // A name that leads elsewhere: the attested link is not called at all.
        _names.Address = IPAddress.Parse("192.0.2.7");
        var calls = 0;
        _wire.Before = _ =>
        {
            calls++;
            return Task.CompletedTask;
        };
        _time.Advance(SignInLimits.StatusInterval);
        await IsSignedInAsync(cookie);
        calls.ShouldBe(0);

        (await KcPairingCommandLine.RunAsync(
            _linked.App.Services, [KcPairingCommandLine.ForgetSameServerSwitch], TextReader.Null, TextWriter.Null, messages,
            inputIsRedirected: false, outputIsPipe: false)).ShouldBe(KcPairingCommandLine.SucceededExitCode);
        await WithLinkedAsync(async context =>
            (await context.Set<AppLinkSource>().AsNoTracking().SingleAsync()).SameServerLinkId.ShouldBeNull());
    }

    [Test]
    public async Task Pairing_without_the_house_setting_marks_nobody_and_takes_a_new_address_of_the_house()
    {
        _providers.Providers.Add(FakeSharedProviders.Provider("openai", "sk-test-shared-0123456789", "https://one.example.com/v1/",
            models: FakeSharedProviders.Model("gpt")));
        string code;
        await using (var scope = _source.Services.CreateAsyncScope())
        {
            code = (await scope.ServiceProvider.GetRequiredService<AppLinkSourceService>()
                .OfferPairingAsync(AppLinkLinkedHost.AppName, "http://127.0.0.1:5100", CancellationToken.None)).Created!.Code;
        }

        await WithLinkedAsync(async (context, services) =>
            (await services.GetRequiredService<AppLinkPairingService>().PairAsync(code, CancellationToken.None))
                .ShouldBe(AppLinkPairingOutcome.Paired));

        await WithLinkedAsync(async context =>
            (await context.Set<OwnerAccount>().AsNoTracking().SingleAsync()).SignInAtHouse.ShouldNotBe(true));
        (await IsSignedInAsync(_ownCookie)).ShouldBeTrue();

        _providers.Providers[0] = FakeSharedProviders.Provider("openai", "sk-test-shared-0123456789", "https://two.example.com/v1/",
            models: FakeSharedProviders.Model("gpt"));
        _time.Advance(TimeSpan.FromDays(1));
        await WithLinkedAsync(async (context, services) =>
        {
            await services.GetRequiredService<AppLinkLinkedService>().RefreshAsync(CancellationToken.None);
        });

        await WithLinkedAsync(async context =>
        {
            var provider = await context.Set<LlmProviderSetting>().AsNoTracking().SingleAsync(row => row.ProviderId == "openai");
            provider.BaseUrl.ShouldBe("https://two.example.com/v1/");
            provider.IsEnabled.ShouldBeTrue();
            (await context.Set<AppLinkSource>().AsNoTracking().SingleAsync()).Notes!.ShouldContain("https://one.example.com/v1/");
            (await context.Set<SignInEvent>().AsNoTracking().CountAsync(row => row.Kind == SignInEventKind.AiAddressChanged))
                .ShouldBe(1);
        });
    }

    [Test]
    public async Task The_owner_is_told_of_a_pairing_by_root_and_of_a_moved_address_by_name_only()
    {
        _providers.Providers.Add(FakeSharedProviders.Provider("openai", "sk-test-shared-0123456789", "https://one.example.com/v1/",
            models: FakeSharedProviders.Model("gpt")));
        string code;
        await using (var scope = _source.Services.CreateAsyncScope())
        {
            code = (await scope.ServiceProvider.GetRequiredService<AppLinkSourceService>()
                .OfferPairingAsync(AppLinkLinkedHost.AppName, "http://127.0.0.1:5100", CancellationToken.None)).Created!.Code;
        }

        await WithLinkedAsync(async (context, services) =>
        {
            var pairing = services.GetRequiredService<AppLinkPairingService>();
            (await pairing.PairAsync("no code", CancellationToken.None)).ShouldNotBe(AppLinkPairingOutcome.Paired);
            _notices.Told.ShouldBeEmpty();
            (await pairing.PairAsync(code, CancellationToken.None)).ShouldBe(AppLinkPairingOutcome.Paired);
            var source = await context.Set<AppLinkSource>().AsNoTracking().SingleAsync();
            _notices.Told.ShouldBe([(source.LinkId, OwnerSecurityNoticeKind.ConnectedToHouse, source.SourceName, Now())]);
        });

        _notices.Told.Clear();
        _providers.Providers[0] = FakeSharedProviders.Provider("openai", "sk-test-shared-0123456789", "https://two.example.com/v1/",
            models: FakeSharedProviders.Model("gpt"));
        for (var check = 0; check < 2; check++)
        {
            _time.Advance(TimeSpan.FromDays(1));
            await WithLinkedAsync((_, services) => services.GetRequiredService<AppLinkLinkedService>().RefreshAsync(CancellationToken.None));
        }

        var told = _notices.Told.ShouldHaveSingleItem();
        told.Kind.ShouldBe(OwnerSecurityNoticeKind.AiAddressChanged);
        told.Name.ShouldNotBeNullOrWhiteSpace();
        told.Name.ShouldNotContain("example.com");
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Pairing_with_a_house_without_providers_says_in_four_languages_that_the_earlier_ones_stay(bool houseHasOne)
    {
        await WithLinkedAsync(async context =>
        {
            context.Add(new LlmProviderSetting
            {
                Id = Guid.NewGuid(), ProviderId = "earlier", ProviderName = "Earlier AI", BaseUrl = "https://earlier.example.com/v1/",
                IsEnabled = true, IsShared = true, RequiresApiKey = true, ProtectedApiKey = "stored",
            });
            await context.SaveChangesAsync();
        });
        if (houseHasOne)
        {
            _providers.Providers.Add(FakeSharedProviders.Provider("openai", "sk-test-shared-0123456789", models: FakeSharedProviders.Model("gpt")));
        }

        var offered = AppLinkPairingCodeLine.Write(await OfferedCodeAsync("http://127.0.0.1:5100"));
        var messages = new StringWriter();
        await WithLinkedAsync(async (_, services) =>
            (await KcPairingCommandLine.RunAsync(
                services, [KcPairingCommandLine.LinkSwitch], new StringReader(offered), TextWriter.Null, messages,
                inputIsRedirected: true, outputIsPipe: false)).ShouldBe(KcPairingCommandLine.SucceededExitCode, messages.ToString()));

        var said = messages.ToString();
        foreach (var words in new[] { "has not taken over an AI provider", "noch keinen KI-Anbieter", "encore repris aucun fournisseur", "ancora ripreso alcun fornitore" })
        {
            said.Contains(words, StringComparison.Ordinal).ShouldBe(!houseHasOne, said);
        }

        said.Contains("Earlier AI", StringComparison.Ordinal).ShouldBe(!houseHasOne);
        await WithLinkedAsync(async context =>
        {
            var earlier = await context.Set<LlmProviderSetting>().AsNoTracking().SingleAsync(row => row.ProviderId == "earlier");
            earlier.IsEnabled.ShouldBe(!houseHasOne);
            earlier.ProtectedApiKey.ShouldBe(houseHasOne ? null : "stored");
        });
    }

    [TestCase("https://own.example.com/v1/", "sk-test-own-1234567890", true)]
    [TestCase("https://own.example.com/v1/", "sk-test-own-1234567890", false)]
    [TestCase("http://localhost:11434/v1/", null, true)]
    public async Task Pairing_never_replaces_an_own_provider_and_the_card_can(string address, string? ownKey, bool isOn)
    {
        await AddOwnAsync(address, ownKey, isOn);
        var before = await OwnRowAsync();
        ShareAtHouse(defaultModel: "openai-model");

        // Pairing a second time changes nothing about it either.
        for (var pairing = 0; pairing < 2; pairing++)
        {
            var said = await LinkToHouseAsync();

            (await OwnRowAsync()).ShouldBe(before);
            await WithLinkedAsync(async context =>
            {
                (await context.Set<LlmModelSetting>().AsNoTracking().SingleAsync(row => row.ModelId == "own-model"))
                    .ShouldSatisfyAllConditions(model => model.IsEnabled.ShouldBeTrue(), model => model.IsDefault.ShouldBeTrue());
                var other = await context.Set<LlmProviderSetting>().AsNoTracking().SingleAsync(row => row.ProviderId == "mistral");
                other.IsShared.ShouldBeTrue();
                other.IsEnabled.ShouldBeTrue();
                Unprotect(other.ProtectedApiKey).ShouldBe(HouseMistralKey);
                (await context.Set<AppLinkSource>().AsNoTracking().SingleAsync()).State.ShouldBe(AppLinkLinkState.Active);
            });
            foreach (var words in new[]
            {
                "wait for the owner's consent", "warten auf die Zustimmung", "attendent l’accord", "attendono il consenso",
                "«Settings from another app»", "«Einstellungen von einer anderen App»", "« Réglages d'une autre application »", "«Impostazioni da un'altra app»",
            })
            {
                said.ShouldContain(words, Case.Sensitive);
            }

            said.ShouldContain("openai name");
            said.ShouldNotContain("mistral name");
            foreach (var secret in new[] { HouseOpenAiKey, HouseMistralKey, ownKey, before.ProtectedApiKey }.OfType<string>())
            {
                said.ShouldNotContain(secret);
                _logs.Entries.ShouldAllBe(entry => !entry.Message.Contains(secret));
            }
        }

        // "Use these" on the card: what the preview showed is applied.
        await WithLinkedAsync(async (_, services) =>
        {
            var linked = services.GetRequiredService<AppLinkLinkedService>();
            (await linked.StatusAsync(CancellationToken.None)).Notes!.Providers
                .Single(entry => entry.ProviderId == "openai").Kind.ShouldBe(AppLinkEntryKind.AwaitsConfirmation);
            var preview = (await linked.PreviewAsync(CancellationToken.None)).Preview.ShouldNotBeNull();
            preview.Notes.Providers.Single(entry => entry.ProviderId == "openai").Kind.ShouldBe(AppLinkEntryKind.Replaces);
            (await linked.ApplyAsync(preview.ContentTag, CancellationToken.None)).ShouldBe(AppLinkOutcome.Done);
        });
        var agreed = await OwnRowAsync();
        agreed.Id.ShouldBe(before.Id);
        agreed.IsShared.ShouldBeTrue();
        agreed.IsEnabled.ShouldBeTrue();
        agreed.BaseUrl.ShouldBe("https://openai.example.com/v1/");
        Unprotect(agreed.ProtectedApiKey).ShouldBe(HouseOpenAiKey);
    }

    [Test]
    public async Task Pairing_names_no_waiting_provider_when_none_is_an_own_one()
    {
        ShareAtHouse(defaultModel: null);

        var said = await LinkToHouseAsync();

        said.ShouldNotContain("consent");
        await WithLinkedAsync(async context =>
            (await context.Set<LlmProviderSetting>().AsNoTracking().Where(row => row.ProviderId == "openai" || row.ProviderId == "mistral").ToListAsync())
                .ShouldAllBe(row => row.IsShared && row.IsEnabled));
    }

    [Test]
    public async Task A_provider_that_changes_while_the_pairing_stores_is_no_success()
    {
        ShareAtHouse(defaultModel: null);
        await WithLinkedAsync(async context =>
        {
            context.Add(new LlmProviderSetting
            {
                Id = Guid.NewGuid(), ProviderId = "mistral", ProviderName = "Earlier", BaseUrl = "https://earlier.example.com/v1/",
                IsEnabled = true, IsShared = true, RequiresApiKey = true, ProtectedApiKey = "stored",
            });
            await context.SaveChangesAsync();
        });
        var code = await OfferedCodeAsync("http://127.0.0.1:5100");
        _wire.Before = request => request.RequestUri!.AbsolutePath.Contains("sections", StringComparison.Ordinal)
            ? ArmOwnerInputAsync()
            : Task.CompletedTask;

        await PairShouldEndAsync(code, AppLinkPairingOutcome.NotApplied);

        Task ArmOwnerInputAsync()
        {
            _ownerInput.Sql = "UPDATE llm_provider_setting SET priority = priority + 1 WHERE provider_id = 'mistral'";
            return Task.CompletedTask;
        }
    }

    [Test]
    public async Task Pairing_takes_the_default_of_the_house_at_once_without_an_own_one_and_follows_it_when_paired_again()
    {
        ShareAtHouse(defaultModel: "openai-model");

        foreach (var expected in new[] { "openai-model", "mistral-model" })
        {
            _providers.DefaultModelId = expected;
            (await LinkToHouseAsync()).ShouldNotContain("default model");
            await WithLinkedAsync(async context =>
                (await context.Set<LlmModelSetting>().AsNoTracking().SingleAsync(row => row.IsDefault)).ModelId.ShouldBe(expected));
        }
    }

    private const string HouseOpenAiKey = "sk-test-house-openai-0123";
    private const string HouseMistralKey = "sk-test-house-mistral-456";

    private void ShareAtHouse(string? defaultModel)
    {
        _providers.Providers.Add(FakeSharedProviders.Provider("openai", HouseOpenAiKey, models: FakeSharedProviders.Model("openai-model")));
        _providers.Providers.Add(FakeSharedProviders.Provider("mistral", HouseMistralKey, models: FakeSharedProviders.Model("mistral-model")));
        _providers.DefaultModelId = defaultModel;
    }

    private Task AddOwnAsync(string address, string? key, bool isOn) => WithLinkedAsync(async (context, services) =>
    {
        context.Add(new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = "openai", ProviderName = "My own", BaseUrl = address, ApiVersion = "own-version", Priority = 7,
            IsEnabled = isOn, RequiresApiKey = key is not null,
            ProtectedApiKey = key is null ? null : services.GetRequiredService<ISecretProtector>().Protect(key),
        });
        context.Add(new LlmModelSetting
        {
            Id = Guid.NewGuid(), ModelId = "own-model", ModelName = "Own model", ApiModelId = "own-model", ProviderId = "openai",
            IsEnabled = true, IsDefault = true,
        });
        await context.SaveChangesAsync();
    });

    private async Task<(Guid Id, string? BaseUrl, string? ProtectedApiKey, bool IsEnabled, bool IsShared, string? ApiVersion, int Priority, string Name)> OwnRowAsync()
    {
        await using var scope = _linked.App.Services.CreateAsyncScope();
        var row = await scope.ServiceProvider.GetRequiredService<SignInLinkedTestDbContext>().Set<LlmProviderSetting>()
            .AsNoTracking().SingleAsync(provider => provider.ProviderId == "openai");
        return (row.Id, row.BaseUrl, row.ProtectedApiKey, row.IsEnabled, row.IsShared, row.ApiVersion, row.Priority, row.ProviderName);
    }

    private string Unprotect(string? protectedKey) =>
        _linked.App.Services.GetRequiredService<ISecretProtector>().Unprotect(protectedKey.ShouldNotBeNull());

    private async Task<string> LinkToHouseAsync()
    {
        var offered = AppLinkPairingCodeLine.Write(await OfferedCodeAsync("http://127.0.0.1:5100"));
        var messages = new StringWriter();
        await WithLinkedAsync(async (_, services) =>
            (await KcPairingCommandLine.RunAsync(
                services, [KcPairingCommandLine.LinkSwitch], new StringReader(offered), TextWriter.Null, messages,
                inputIsRedirected: true, outputIsPipe: false)).ShouldBe(KcPairingCommandLine.SucceededExitCode, messages.ToString()));
        return messages.ToString();
    }

    [Test]
    public async Task Pairing_leaves_an_own_default_model_and_names_the_open_question()
    {
        await AddOwnAsync("https://own.example.com/v1/", "sk-test-own-1234567890", isOn: true);
        ShareAtHouse(defaultModel: "mistral-model");

        for (var pairing = 0; pairing < 2; pairing++)
        {
            var said = await LinkToHouseAsync();
            foreach (var words in new[]
            {
                "The default model here stays «Own model»", "Das Standardmodell bleibt hier «Own model»",
                "Le modèle par défaut reste ici « Own model »", "Il modello predefinito qui resta «Own model»",
                "«mistral-model name» (mistral name, mistral.example.com)",
            })
            {
                said.ShouldContain(words, Case.Sensitive);
            }

            said.ShouldNotContain(HouseMistralKey);
        }

        await WithLinkedAsync(async (context, services) =>
        {
            var question = (await services.GetRequiredService<AppLinkLinkedService>().StatusAsync(CancellationToken.None)).Notes!.DefaultQuestion;
            question.ShouldNotBeNull().ModelId.ShouldBe("mistral-model");
            (await context.Set<LlmModelSetting>().AsNoTracking().SingleAsync(row => row.IsDefault)).ModelId.ShouldBe("own-model");
            var provider = await context.Set<LlmProviderSetting>().AsNoTracking().SingleAsync(row => row.ProviderId == "openai");
            var model = await context.Set<LlmModelSetting>().AsNoTracking().SingleAsync(row => row.ModelId == "own-model");
            services.GetRequiredService<LlmEndpointPolicy>().IsUsable(model, provider).ShouldBeTrue();
            (await services.GetRequiredService<LlmProviderRest>().IsRestingAsync(provider, CancellationToken.None)).ShouldBeFalse();
        });
    }

    [Test]
    public async Task Pairing_asks_about_an_own_default_model_whose_provider_is_switched_off_and_nothing_answers_meanwhile()
    {
        await AddOwnAsync("https://own.example.com/v1/", "sk-test-own-1234567890", isOn: false);
        ShareAtHouse(defaultModel: "mistral-model");

        var said = await LinkToHouseAsync();

        foreach (var words in new[]
        {
            "«Own model», which cannot be used at the moment", "«Choose myself»", "«Selbst wählen»", "« Choisir moi-même »", "«Scelgo io»",
        })
        {
            said.ShouldContain(words, Case.Sensitive);
        }

        said.ShouldNotContain("«Keep the current one»");
        await WithLinkedAsync(async (context, services) =>
        {
            (await context.Set<LlmModelSetting>().AsNoTracking().SingleAsync(row => row.IsDefault)).ModelId.ShouldBe("own-model");
            (await services.GetRequiredService<ILlmProviderFactory>().ResolveDefaultAsync(CancellationToken.None)).ShouldBeNull();
        });
    }

    [Test]
    public async Task Pairing_takes_one_code_only()
    {
        var offered = AppLinkPairingCodeLine.Write(await OfferedCodeAsync("http://127.0.0.1:5100"));

        await WithLinkedAsync(async (_, services) =>
        {
            var messages = new StringWriter();
            (await KcPairingCommandLine.RunAsync(
                services, [KcPairingCommandLine.LinkSwitch], new StringReader(offered + "\n" + offered), TextWriter.Null, messages,
                inputIsRedirected: true, outputIsPipe: false)).ShouldBe(KcPairingCommandLine.NoSecretExitCode, messages.ToString());
        });
    }

    [TestCase("127.0.0.1", 1)]
    [TestCase("192.0.2.7", 0)]
    public async Task On_a_server_the_sign_off_of_a_disconnect_leaves_only_to_this_machine(string resolved, int sent)
    {
        await _linked.DisposeAsync();
        _linked = await StartLinkedAsync(atHouseOnServer: true);
        await PairShouldEndAsync(await OfferedCodeAsync("https://app.example.test"), AppLinkPairingOutcome.Paired);
        var signOffs = 0;
        _wire.Before = request =>
        {
            signOffs += request.Method == HttpMethod.Delete ? 1 : 0;
            return Task.CompletedTask;
        };
        _names.Address = IPAddress.Parse(resolved);

        await WithLinkedAsync(async (_, services) =>
            (await services.GetRequiredService<AppLinkLinkedService>().DisconnectAsync(CancellationToken.None))
                .ShouldNotBeNull().StillListedAtSource.ShouldBe(sent == 0));

        signOffs.ShouldBe(sent);
    }

    [Test]
    public async Task On_a_pc_a_link_to_another_machine_is_never_asked_to_sign_in()
    {
        var attempt = await StartAsync();
        var release = await ApproveAsync(attempt.Request);
        _names.Address = IPAddress.Parse("192.0.2.7");
        var calls = 0;
        _wire.Before = _ =>
        {
            calls++;
            return Task.CompletedTask;
        };

        using var response = await FinishResponseAsync(attempt.AttemptId, release, attempt.Cookie);
        response.IsSuccessStatusCode.ShouldBeFalse();
        await PairShouldEndAsync(await OfferedCodeAsync("http://127.0.0.1:5100"), AppLinkPairingOutcome.SourceUnreachable);

        calls.ShouldBe(0);
    }

    [Test]
    public async Task Linking_on_a_database_from_before_the_attested_link_asks_the_house_for_nothing()
    {
        var code = await OfferedCodeAsync("http://127.0.0.1:5100");
        var calls = 0;
        _wire.Before = _ =>
        {
            calls++;
            return Task.CompletedTask;
        };
        await WithLinkedAsync(context => context.Database.ExecuteSqlRawAsync(
            "ALTER TABLE app_link_source RENAME COLUMN same_server_link_id TO same_server_link_id_aside"));
        try
        {
            await WithLinkedAsync(async (_, services) =>
            {
                var messages = new StringWriter();
                (await KcPairingCommandLine.RunAsync(
                    services, [KcPairingCommandLine.LinkSwitch], new StringReader(AppLinkPairingCodeLine.Write(code) + "\n"), TextWriter.Null,
                    messages, inputIsRedirected: true, outputIsPipe: false))
                    .ShouldBe(KcPairingCommandLine.NotReadyExitCode, messages.ToString());
            });
            calls.ShouldBe(0);
        }
        finally
        {
            await WithLinkedAsync(context => context.Database.ExecuteSqlRawAsync(
                "ALTER TABLE app_link_source RENAME COLUMN same_server_link_id_aside TO same_server_link_id"));
        }
    }

    [TestCase("127.0.0.1", true)]
    [TestCase("192.0.2.7", false)]
    public async Task In_the_local_mode_the_sign_in_is_offered_only_for_a_source_on_this_computer(string resolved, bool offered)
    {
        _names.Address = IPAddress.Parse(resolved);
        using var client = _linked.App.GetTestClient();

        var answer = await client.GetStringAsync(SignInRoutes.SourceName);

        answer.Contains(AppLinkSourceHost.SourceName, StringComparison.Ordinal).ShouldBe(offered);
    }

    [Test]
    public async Task The_way_back_needs_no_house_changes_nothing_unconfirmed_and_leaves_no_owner_and_no_link()
    {
        var calls = 0;
        _wire.Before = _ =>
        {
            calls++;
            return Task.CompletedTask;
        };
        async Task<int> WayBackAsync(params string[] args)
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            return await KcOwnerCommandLine.RunAsync(_linked.App.Services, args, output, error);
        }

        (await WayBackAsync(KcOwnerCommandLine.WayBackSwitch)).ShouldBe(KcOwnerCommandLine.SucceededExitCode);
        (await IsSignedInAsync(_ownCookie)).ShouldBeTrue();
        calls = 0;
        (await WayBackAsync(KcOwnerCommandLine.WayBackSwitch, KcOwnerCommandLine.ConfirmSwitch))
            .ShouldBe(KcOwnerCommandLine.SucceededExitCode);
        calls.ShouldBe(0);

        (await IsSignedInAsync(_ownCookie)).ShouldBeFalse();
        await WithLinkedAsync(async context =>
        {
            (await context.Set<OwnerAccount>().AnyAsync()).ShouldBeFalse();
            (await context.Set<AppLinkSource>().AnyAsync()).ShouldBeFalse();
        });
    }

    [Test]
    public async Task The_state_for_root_tells_a_new_app_an_own_owner_and_a_paired_app_apart()
    {
        // Linked on the web page, with a password of its own: not paired by root.
        (await StateAsync(_linked, ask: false)).ShouldBe(
            [KcOwnerCommandLine.HouseSettingOff, KcOwnerCommandLine.OwnerOwn, KcOwnerCommandLine.HouseLinkNone, AppNameLine]);
        await _linked.DisposeAsync();
        await TestDatabase.ResetAsync();
        _linked = await StartLinkedAsync(atHouseOnServer: true);

        (await StateAsync(_linked, ask: true)).ShouldBe(
            [KcOwnerCommandLine.HouseSettingOn, KcOwnerCommandLine.OwnerNone, KcOwnerCommandLine.HouseLinkNone, AppNameLine,
                KcOwnerCommandLine.HouseLinkNotHeld, KcOwnerCommandLine.HouseAnswerNone]);
    }

    [TestCase(AppLinkLinkState.Preview, KcOwnerCommandLine.HouseLinkNone)]
    [TestCase(AppLinkLinkState.Active, KcOwnerCommandLine.HouseLinkPaired)]
    public async Task A_join_that_ends_early_leaves_no_link_behind(AppLinkLinkState state, string told)
    {
        await _linked.DisposeAsync();
        _linked = await StartLinkedAsync(atHouseOnServer: true);
        await PairShouldEndAsync(await OfferedCodeAsync("https://app.example.test"), AppLinkPairingOutcome.Paired);
        await WithLinkedAsync(context => context.Set<AppLinkSource>().ExecuteUpdateAsync(set => set.SetProperty(row => row.State, state)));
        var before = await StateAsync(_linked, ask: true);
        before.ShouldContain(told);
        before.ShouldContain(KcOwnerCommandLine.HouseLinkHeld);
        await StartAsync();

        await WithLinkedAsync(async (_, services) =>
            (await KcPairingCommandLine.RunAsync(
                services, [KcPairingCommandLine.ForgetSameServerSwitch], TextReader.Null, TextWriter.Null, TextWriter.Null,
                inputIsRedirected: false, outputIsPipe: false)).ShouldBe(KcPairingCommandLine.SucceededExitCode));

        var after = await StateAsync(_linked, ask: true);
        after.ShouldContain(KcOwnerCommandLine.HouseLinkNone);
        after.ShouldContain(KcOwnerCommandLine.HouseLinkNotHeld);
        (await RefusalAsync()).ShouldBe(SignInStartReasons.NotLinked);
    }

    [Test]
    public async Task Marking_the_owner_and_ending_the_sessions_is_one_step()
    {
        await _linked.DisposeAsync();
        _linked = await StartLinkedAsync(atHouseOnServer: true);
        var code = await OfferedCodeAsync("https://app.example.test");
        await WithLinkedAsync(context => context.Database.ExecuteSqlRawAsync(
            "ALTER TABLE owner_session ADD CONSTRAINT no_end_for_this_test CHECK (revoked_utc IS NULL) NOT VALID"));
        try
        {
            await WithLinkedAsync(async (_, services) =>
                await Should.ThrowAsync<Exception>(() => services.GetRequiredService<AppLinkPairingService>().PairAsync(code, CancellationToken.None)));
        }
        finally
        {
            await WithLinkedAsync(context => context.Database.ExecuteSqlRawAsync("ALTER TABLE owner_session DROP CONSTRAINT no_end_for_this_test"));
        }

        (await OwnerAsync()).SignInAtHouse.ShouldNotBe(true);
        await WithLinkedAsync(async context =>
            (await context.Set<OwnerSession>().AsNoTracking().CountAsync(session => session.RevokedUtc == null)).ShouldBe(1));

        await PairShouldEndAsync(await OfferedCodeAsync("https://app.example.test"), AppLinkPairingOutcome.Paired);
        (await OwnerAsync()).SignInAtHouse.ShouldBe(true);
    }

    [Test]
    public async Task The_state_for_root_asks_the_house_only_when_told_and_changes_nothing()
    {
        await PairShouldEndAsync(await OfferedCodeAsync("http://127.0.0.1:5100"), AppLinkPairingOutcome.Paired);
        var calls = 0;
        _wire.Before = _ =>
        {
            calls++;
            return Task.CompletedTask;
        };

        (await StateAsync(_linked, ask: false)).ShouldContain(KcOwnerCommandLine.HouseLinkPaired);
        calls.ShouldBe(0);
        (await StateAsync(_linked, ask: true)).ShouldContain(KcOwnerCommandLine.HouseAnswerHolds);

        _wire.Before = _ => throw new HttpRequestException();
        (await StateAsync(_linked, ask: true)).ShouldContain(KcOwnerCommandLine.HouseAnswerUnreachable);

        _wire.Before = _ => Task.CompletedTask;
        await using (var scope = _source.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppLinkSourceService>().RevokeAllAsync(CancellationToken.None);
        }

        var ended = await StateAsync(_linked, ask: true);
        ended.ShouldContain(KcOwnerCommandLine.HouseLinkPaired);
        ended.ShouldContain(KcOwnerCommandLine.HouseAnswerEnded);
    }

    private const string AppNameLine = KcOwnerCommandLine.AppNameKey + AppLinkLinkedHost.AppName;

    private static async Task<IReadOnlyList<string>> StateAsync(AuthTestHost app, bool ask)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        string[] args = ask ? [KcOwnerCommandLine.WayBackSwitch, KcOwnerCommandLine.AskHouseSwitch] : [KcOwnerCommandLine.WayBackSwitch];
        (await KcOwnerCommandLine.RunAsync(app.App.Services, args, output, error))
            .ShouldBe(KcOwnerCommandLine.SucceededExitCode, error.ToString());
        return output.ToString().Split('\n').Select(line => line.Trim())
            .Where(line => line.Contains('=', StringComparison.Ordinal) && !line.Contains(' ', StringComparison.Ordinal)
                || line.StartsWith(KcOwnerCommandLine.AppNameKey, StringComparison.Ordinal))
            .ToList();
    }

    [Test]
    public async Task The_way_back_leads_out_of_a_new_installation_that_was_never_paired()
    {
        await using var fresh = await StartLinkedAsync(atHouseOnServer: true);
        using var output = new StringWriter();
        using var error = new StringWriter();

        (await KcOwnerCommandLine.RunAsync(
            fresh.App.Services, [KcOwnerCommandLine.WayBackSwitch, KcOwnerCommandLine.ConfirmSwitch], output, error))
            .ShouldBe(KcOwnerCommandLine.SucceededExitCode);
        output.ToString().ShouldContain(KcOwnerCommandLine.HouseSettingOn);

        // The row is gone, the setting is not yet: the app stays closed, and a second run goes through.
        (await KcOwnerCommandLine.RunAsync(fresh.App.Services, [KcOwnerCommandLine.SetupLinkSwitch], output, error))
            .ShouldBe(KcOwnerCommandLine.FailedExitCode);
        (await KcOwnerCommandLine.RunAsync(
            fresh.App.Services, [KcOwnerCommandLine.WayBackSwitch, KcOwnerCommandLine.ConfirmSwitch], output, error))
            .ShouldBe(KcOwnerCommandLine.SucceededExitCode);
    }

    [Test]
    public async Task On_a_server_a_code_for_an_http_address_is_not_used()
    {
        await _linked.DisposeAsync();
        _linked = await StartLinkedAsync(atHouseOnServer: true);
        var code = AppLinkCode.Create("http://127.0.0.1:5090").Format();

        await PairShouldEndAsync(code, AppLinkPairingOutcome.CodeNotValid);
    }

    [Test]
    public async Task A_pairing_whose_settings_cannot_be_fetched_is_removed_again()
    {
        var code = await OfferedCodeAsync("http://127.0.0.1:5100");
        _wire.Before = request => request.RequestUri!.AbsolutePath.Contains("sections", StringComparison.Ordinal)
            ? throw new HttpRequestException()
            : Task.CompletedTask;

        await PairShouldEndAsync(code, AppLinkPairingOutcome.NotApplied);

        await WithLinkedAsync(async context => (await context.Set<AppLinkSource>().AnyAsync()).ShouldBeFalse());
    }

    [Test]
    public async Task A_code_offered_for_another_origin_leaves_the_earlier_link_as_it_is()
    {
        var code = await OfferedCodeAsync("http://127.0.0.1:5999");

        await PairShouldEndAsync(code, AppLinkPairingOutcome.ReturnOriginDiffers);

        await WithLinkedAsync(async context =>
        {
            var source = await context.Set<AppLinkSource>().AsNoTracking().SingleAsync();
            source.LinkId.ShouldBe(_link.Id);
            source.State.ShouldBe(AppLinkLinkState.Active);
        });
    }

    private async Task<string> OfferedCodeAsync(string origin)
    {
        await using var scope = _source.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<AppLinkSourceService>()
            .OfferPairingAsync(AppLinkLinkedHost.AppName, origin, CancellationToken.None)).Created!.Code;
    }

    private Task PairShouldEndAsync(string code, AppLinkPairingOutcome outcome) =>
        WithLinkedAsync(async (_, services) =>
            (await services.GetRequiredService<AppLinkPairingService>().PairAsync(code, CancellationToken.None)).ShouldBe(outcome));

    [Test]
    public async Task A_session_that_holds_stores_the_link_of_a_web_connect()
    {
        var code = await OwnerCodeWithoutLinkAsync();

        using var connected = await _linked.PostAsync("/" + AppLinkRoutes.Source, new { code }, _ownCookie);

        connected.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await CountLinksAsync()).ShouldBe(1);
        (await StateOfNewClientAsync()).ShouldBe(AppLinkClientState.Active);
    }

    [Test]
    public async Task An_owner_reset_during_a_web_connect_leaves_no_link_and_the_source_is_told()
    {
        var code = await OwnerCodeWithoutLinkAsync();
        DuringTheExchange(() => WithLinkedAsync(async (_, services) =>
            (await services.GetRequiredService<IOwnerReset>().ResetAsync(_time.GetUtcNow().UtcDateTime)).ShouldBeTrue()));

        using var connected = await _linked.PostAsync("/" + AppLinkRoutes.Source, new { code }, _ownCookie);

        (await CountLinksAsync()).ShouldBe(0);
        connected.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await StateOfNewClientAsync()).ShouldBe(AppLinkClientState.Revoked);
    }

    [Test]
    public async Task A_credential_number_that_moves_during_a_web_connect_leaves_no_link_and_says_so()
    {
        var code = await OwnerCodeWithoutLinkAsync();
        DuringTheExchange(() => WithLinkedAsync(async context =>
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            await OwnerCredentials.RaiseAsync(context);
            await transaction.CommitAsync();
        }));

        using var connected = await _linked.PostAsync("/" + AppLinkRoutes.Source, new { code }, _ownCookie);

        (await CountLinksAsync()).ShouldBe(0);
        connected.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await connected.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("access-data-moved");
        (await StateOfNewClientAsync()).ShouldBe(AppLinkClientState.Revoked);
    }

    [Test]
    public async Task A_refused_link_the_source_could_not_be_told_about_is_logged_with_its_id_only()
    {
        var code = await OwnerCodeWithoutLinkAsync();
        DuringTheExchange(() => WithLinkedAsync(async (_, services) =>
            (await services.GetRequiredService<IOwnerReset>().ResetAsync(_time.GetUtcNow().UtcDateTime)).ShouldBeTrue()));
        var exchange = _wire.Before!;
        _wire.Before = request => request.Method == HttpMethod.Delete
            ? throw new HttpRequestException("The source is away.")
            : exchange(request);

        using var connected = await _linked.PostAsync("/" + AppLinkRoutes.Source, new { code }, _ownCookie);

        connected.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await StateOfNewClientAsync()).ShouldNotBe(AppLinkClientState.Revoked);
        var linkId = Guid.Empty;
        await WithSourceAsync(async context =>
            linkId = await context.Set<AppLinkClient>().Where(client => client.Id != _link.Id).Select(client => client.Id).SingleAsync());
        _logs.Entries.Where(entry => entry.Category == typeof(AppLinkLinkedService).FullName && entry.Template.Contains("did not confirm"))
            .ShouldHaveSingleItem().Message
            .ShouldBe($"The refused link {linkId} was not stored, and the source did not confirm its sign-off; it may still list this app");
    }

    private async Task<string> OwnerCodeWithoutLinkAsync()
    {
        await WithLinkedAsync(context => context.Set<AppLinkSource>().ExecuteDeleteAsync());
        await using var scope = _source.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<AppLinkSourceService>().CreateCodeAsync(null, CancellationToken.None))
            .Created!.Code;
    }

    private void DuringTheExchange(Func<Task> step)
    {
        var done = false;
        _wire.Before = async request =>
        {
            if (!done && request.RequestUri!.AbsolutePath == "/" + AppLinkRoutes.Exchange)
            {
                done = true;
                await step();
            }
        };
    }

    private async Task<int> CountLinksAsync()
    {
        var count = 0;
        await WithLinkedAsync(async context => count = await context.Set<AppLinkSource>().CountAsync());
        return count;
    }

    private async Task<AppLinkClientState> StateOfNewClientAsync()
    {
        var state = AppLinkClientState.Waiting;
        await WithSourceAsync(async context => state = await context.Set<AppLinkClient>().Where(client => client.Id != _link.Id)
            .Select(client => client.State).SingleAsync());
        return state;
    }

    [Test]
    public async Task Forgetting_on_a_database_from_before_the_attested_link_has_nothing_to_do()
    {
        await WithLinkedAsync(context => context.Database.ExecuteSqlRawAsync(
            "ALTER TABLE app_link_source RENAME COLUMN same_server_link_id TO same_server_link_id_aside"));
        try
        {
            await WithLinkedAsync(async (_, services) =>
            {
                var messages = new StringWriter();
                (await KcPairingCommandLine.RunAsync(
                    services, [KcPairingCommandLine.ForgetSameServerSwitch], TextReader.Null, TextWriter.Null, messages,
                    inputIsRedirected: false, outputIsPipe: false)).ShouldBe(KcPairingCommandLine.SucceededExitCode, messages.ToString());
            });
        }
        finally
        {
            await WithLinkedAsync(context => context.Database.ExecuteSqlRawAsync(
                "ALTER TABLE app_link_source RENAME COLUMN same_server_link_id_aside TO same_server_link_id"));
        }
    }

    [Test]
    public async Task A_web_connect_that_ends_during_the_pairing_is_not_attested()
    {
        string code = null!;
        await using (var scope = _source.Services.CreateAsyncScope())
        {
            code = (await scope.ServiceProvider.GetRequiredService<AppLinkSourceService>()
                .OfferPairingAsync(AppLinkLinkedHost.AppName, "http://127.0.0.1:5100", CancellationToken.None)).Created!.Code;
        }

        var other = Guid.NewGuid();
        _linkSave.After(() => WriteAsAnotherProcessAsync(other));

        await WithLinkedAsync(async (_, services) =>
            (await services.GetRequiredService<AppLinkPairingService>().PairAsync(code, CancellationToken.None))
                .ShouldBe(AppLinkPairingOutcome.ChangedMeanwhile));

        await WithLinkedAsync(async context =>
        {
            var source = await context.Set<AppLinkSource>().AsNoTracking().SingleAsync();
            source.LinkId.ShouldBe(other);
            source.SameServerLinkId.ShouldBeNull();
        });
    }

    [Test]
    public async Task A_revocation_of_the_old_link_leaves_a_link_another_process_wrote_meanwhile()
    {
        await WithSourceAsync(context => context.Set<AppLinkClient>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.State, AppLinkClientState.Revoked)));
        var other = Guid.NewGuid();
        var written = false;
        _wire.Before = async _ =>
        {
            if (!written)
            {
                written = true;
                await WriteAsAnotherProcessAsync(other);
            }
        };

        await WithLinkedAsync(async (_, services) =>
            await services.GetRequiredService<AppLinkLinkedService>().RefreshAsync(CancellationToken.None));

        written.ShouldBeTrue();
        await WithLinkedAsync(async context =>
        {
            var source = await context.Set<AppLinkSource>().AsNoTracking().SingleAsync();
            source.LinkId.ShouldBe(other);
            source.State.ShouldBe(AppLinkLinkState.Preview);
            source.ProtectedToken.ShouldBe(OtherSecret);
            source.ProtectedLinkKey.ShouldBe(OtherSecret);
        });
    }

    // A context of its own, as the other process has one.
    private Task WriteAsAnotherProcessAsync(Guid linkId) =>
        WithLinkedAsync(async context =>
            await context.Set<AppLinkSource>().ExecuteUpdateAsync(set => set
                .SetProperty(row => row.LinkId, linkId)
                // Every writer of a new link drops what root attested about the one before.
                .SetProperty(row => row.SameServerLinkId, (Guid?)null)
                .SetProperty(row => row.State, AppLinkLinkState.Preview)
                .SetProperty(row => row.ProtectedToken, OtherSecret)
                .SetProperty(row => row.ProtectedLinkKey, OtherSecret)));

    [Test]
    public async Task A_yes_of_the_source_opens_a_session_that_is_never_fresh_and_never_outlives_the_source()
    {
        SourceLives(TimeSpan.FromHours(3));

        var cookie = await SignInAsync();

        (await SignedInViaAsync(cookie)).ShouldBe("Source");
        (await SignedInViaAsync(_ownCookie)).ShouldBe("Password");
        _time.Advance(TimeSpan.FromSeconds(1));
        using var password = await _linked.PostAsync(
            "/api/session/password", new { currentPassword = AuthTestHost.Password, newPassword = "another long password" }, cookie);
        using var authenticator = await _linked.PostAsync("/api/session/totp/enrolment", new { }, cookie);
        password.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        authenticator.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var session = await DerivedRowAsync();
        session.AuthMethod.ShouldBe(OwnerAuthMethod.Linked);
        session.AuthenticatedUtc.ShouldBe(DateTime.UnixEpoch);
        session.AbsoluteExpiresUtc.ShouldBeLessThanOrEqualTo(Now().AddHours(3));
    }

    [TestCase(McpRoutes.Tokens)]
    [TestCase(DevicesRoutes.PairingCode)]
    [TestCase(AppLinkRoutes.Source)]
    [TestCase(AppLinkRoutes.SourceApply)]
    public async Task A_derived_session_one_second_old_gets_403_where_a_fresh_sign_in_is_demanded(string route)
    {
        var cookie = await SignInAsync();
        _time.Advance(TimeSpan.FromSeconds(1));

        using var derived = await _linked.PostAsync("/" + route, new { name = "x", code = "x", contentTag = "x" }, cookie);
        using var own = await _linked.PostAsync("/" + route, new { name = "x", code = "x", contentTag = "x" }, _ownCookie);

        derived.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        own.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task A_revocation_heard_from_the_source_ends_the_sessions_once_and_the_password_works_again()
    {
        await SignInAsync();
        await WithSourceAsync(context => context.Set<AppLinkClient>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.State, AppLinkClientState.Revoked)));
        (await IsSignedInAsync(_ownCookie)).ShouldBeFalse();
        using var login = await _linked.PostAsync("/api/session/login", new { password = AuthTestHost.Password });
        var newer = AuthTestHost.SessionCookie(login);
        _time.Advance(SignInLimits.StatusInterval);

        (await RefusalAsync()).ShouldBe(SignInStartReasons.LinkEnded);

        (await IsSignedInAsync(newer)).ShouldBeTrue();
    }

    [Test]
    public async Task Knowing_the_attempt_id_alone_signs_nothing_out()
    {
        var attempt = await StartAsync();
        var release = await ApproveAsync(attempt.Request);
        using var finished = await FinishResponseAsync(attempt.AttemptId, release, attempt.Cookie);
        var cookie = AuthTestHost.SessionCookie(finished);
        var forged = attempt.Cookie[..(attempt.Cookie.IndexOf('=') + 1)] + SignInVerifier.Create().Format();

        using var logout = await _linked.PostAsync("/api/session/logout", cookie: forged);

        (await IsSignedInAsync(cookie)).ShouldBeTrue();
        _sessions.Ended.ShouldBeEmpty();
    }

    [Test]
    public async Task The_sign_in_page_learns_the_name_of_the_source_and_the_apps_own_origin_and_nothing_else()
    {
        using var linked = await _linked.GetAsync("/api/app-link/sign-in/source");

        (await linked.Content.ReadAsStringAsync()).ShouldBe(
            $"{{\"name\":\"{AppLinkSourceHost.SourceName}\",\"returnOrigin\":\"http://127.0.0.1:5100\"}}");
        linked.Headers.CacheControl!.NoStore.ShouldBeTrue();

        (await _linked.SendAsync(HttpMethod.Delete, "/api/app-link/source", cookie: _ownCookie)).IsSuccessStatusCode.ShouldBeTrue();
        using var alone = await _linked.GetAsync("/api/app-link/sign-in/source");
        (await alone.Content.ReadAsStringAsync()).ShouldBe("{\"name\":null,\"returnOrigin\":\"http://127.0.0.1:5100\"}");
    }

    [Test]
    public async Task A_step_up_with_the_own_password_makes_it_fresh_but_leaves_it_derived()
    {
        var cookie = await SignInAsync();

        using var stepUp = await _linked.PostAsync("/api/session/step-up", new { password = AuthTestHost.Password }, cookie);

        stepUp.IsSuccessStatusCode.ShouldBeTrue();
        (await DerivedRowAsync()).AuthenticatedUtc.ShouldBeGreaterThan(Now().AddMinutes(-1));
        (await SignedInViaAsync(cookie)).ShouldBe("Source");
    }

    [Test]
    public async Task Wrong_own_passwords_are_braked_across_derived_sessions_and_count_on_the_password_way()
    {
        const int PerSession = 3;
        var first = await SignInAsync();
        for (var attempt = 0; attempt < PerSession; attempt++)
        {
            await StepUpAsync(first, "wrong password here");
        }

        var second = await SignInAsync();
        var statuses = new List<HttpStatusCode>();
        for (var attempt = 0; attempt < PerSession; attempt++)
        {
            statuses.Add(await StepUpAsync(second, "wrong password here"));
        }

        statuses.ShouldContain(HttpStatusCode.TooManyRequests);
        // A third session has its own brake untouched: only the shared one can hold even the right password.
        (await StepUpAsync(await SignInAsync(), AuthTestHost.Password)).ShouldBe(HttpStatusCode.TooManyRequests);
        await WithLinkedAsync(async context =>
            (await context.Database.SqlQueryRaw<int>("SELECT failures AS \"Value\" FROM auth_throttle WHERE key = 'pw:global'")
                .SingleAsync()).ShouldBeGreaterThan(0));
        // The owner's own session has its own brake and is not held by the derived ones.
        (await StepUpAsync(_ownCookie, AuthTestHost.Password)).ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_lock_of_the_password_way_from_outside_does_not_hold_a_derived_step_up()
    {
        var cookie = await SignInAsync();
        for (var attempt = 0; attempt < AuthThrottleDefaults.PasswordPathMaxFailures; attempt++)
        {
            using var refused = await _linked.PostAsync("/api/session/login", new { password = "wrong password here" });
        }

        (await StepUpAsync(cookie, "wrong password here")).ShouldNotBe(HttpStatusCode.TooManyRequests);
        (await StepUpAsync(cookie, AuthTestHost.Password)).ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task<HttpStatusCode> StepUpAsync(string cookie, string password)
    {
        using var response = await _linked.PostAsync("/api/session/step-up", new { password }, cookie);
        return response.StatusCode;
    }

    [Test]
    public async Task Only_the_browser_that_started_can_finish_and_a_failed_try_uses_nothing_up()
    {
        var mine = await StartAsync();
        var other = await StartAsync();
        var release = await ApproveAsync(mine.Request);

        (await FinishAsync(mine.AttemptId, release, cookie: null)).ShouldBe(HttpStatusCode.Conflict);
        (await FinishAsync(mine.AttemptId, release, other.Cookie)).ShouldBe(HttpStatusCode.Conflict);
        (await FinishAsync(other.AttemptId, release, other.Cookie)).ShouldBe(HttpStatusCode.Conflict);
        (await FinishAsync(mine.AttemptId, release, mine.Cookie)).ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Two_windows_that_start_together_end_in_one_derived_session()
    {
        var bar = await StartAsync();
        var window = await StartAsync();
        var barRelease = await ApproveAsync(bar.Request);
        var windowRelease = await ApproveAsync(window.Request);
        using var first = await FinishResponseAsync(bar.AttemptId, barRelease, bar.Cookie);
        var cookie = AuthTestHost.SessionCookie(first);

        (await FinishAsync(window.AttemptId, windowRelease, window.Cookie + "; " + cookie)).ShouldBe(HttpStatusCode.NoContent);

        (await CountDerivedAsync()).ShouldBe(1);
        (await SignedInViaAsync(cookie)).ShouldBe("Source");
    }

    [Test]
    public async Task At_most_three_attempts_of_one_address_are_open_and_its_oldest_gives_way()
    {
        var oldest = await StartAsync();
        var release = await ApproveAsync(oldest.Request);
        for (var index = 0; index < SignInLimits.MaxOpenAttemptsPerAddress; index++)
        {
            await StartAsync();
        }

        (await FinishAsync(oldest.AttemptId, release, oldest.Cookie)).ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task An_attempt_is_void_after_five_minutes()
    {
        var attempt = await StartAsync();
        _time.Advance(SignInLimits.AttemptLifetime);
        var release = await ApproveAsync(attempt.Request);

        (await FinishAsync(attempt.AttemptId, release, attempt.Cookie)).ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task The_addresses_of_one_network_of_64_bits_share_their_few_attempts()
    {
        for (var host = 1; host <= SignInLimits.MaxOpenAttempts; host++)
        {
            using var response = await _linked.PostAsync(SignInRoutes.Start, address: $"2001:db8::{host:x}");
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using var stranger = await _linked.PostAsync(SignInRoutes.Start, address: "2001:db8:1::1");

        stranger.StatusCode.ShouldBe(HttpStatusCode.OK, await stranger.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task A_flood_of_start_never_locks_the_owner_out_of_the_password()
    {
        var last = HttpStatusCode.OK;
        for (var index = 0; index <= KcAuthFloodGate.PermitsPerWindow; index++)
        {
            using var response = await _linked.PostAsync(SignInRoutes.Start);
            last = response.StatusCode;
        }

        using var login = await _linked.PostAsync("/api/session/login", new { password = AuthTestHost.Password });

        last.ShouldBe(HttpStatusCode.TooManyRequests);
        login.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Start_says_why_it_gives_no_attempt()
    {
        await SetSectionsAsync("ai-providers");
        (await RefusalAsync()).ShouldBe(SignInStartReasons.NoRight);
        _wire.Instead = _ => throw new HttpRequestException("off");
        (await RefusalAsync()).ShouldBe(SignInStartReasons.Unreachable);
        _wire.Instead = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };
        (await RefusalAsync()).ShouldBe(SignInStartReasons.Unreachable);
        _wire.Instead = null;
        await WithLinkedAsync(context => context.Set<AppLinkSource>().ExecuteDeleteAsync());
        (await RefusalAsync()).ShouldBe(SignInStartReasons.NotLinked);
    }

    [Test]
    public async Task The_end_of_the_source_session_ends_only_the_derived_session_at_the_next_question()
    {
        var cookie = await SignInAsync();
        _sessions.Living.Clear();

        (await IsSignedInAsync(cookie)).ShouldBeTrue();
        _time.Advance(SignInLimits.StatusInterval);

        (await IsSignedInAsync(cookie)).ShouldBeFalse();
        (await IsSignedInAsync(_ownCookie)).ShouldBeTrue();
    }

    [Test]
    public async Task Taking_the_right_away_ends_the_derived_session_only()
    {
        var cookie = await SignInAsync();
        await SetSectionsAsync("ai-providers");
        _time.Advance(SignInLimits.StatusInterval);

        (await IsSignedInAsync(_ownCookie)).ShouldBeTrue();
        (await IsSignedInAsync(cookie)).ShouldBeFalse();
    }

    [Test]
    public async Task A_refused_link_token_ends_derived_sessions_only()
    {
        var cookie = await SignInAsync();
        await WithSourceAsync(context => context.Set<AppLinkClient>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.TokenHash, new string('0', 64))));
        _time.Advance(SignInLimits.StatusInterval);

        (await IsSignedInAsync(_ownCookie)).ShouldBeTrue();
        (await IsSignedInAsync(cookie)).ShouldBeFalse();
    }

    [Test]
    public async Task Revoked_at_the_source_ends_every_session_also_the_own_password_one()
    {
        var cookie = await SignInAsync();
        await WithSourceAsync(context => context.Set<AppLinkClient>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.State, AppLinkClientState.Revoked)));

        (await IsSignedInAsync(_ownCookie)).ShouldBeFalse();
        (await IsSignedInAsync(cookie)).ShouldBeFalse();
    }

    [Test]
    public async Task A_revocation_noted_in_the_link_row_ends_every_session_once()
    {
        _wire.Instead = _ => throw new HttpRequestException("off");
        await WithLinkedAsync(context => context.Set<AppLinkSource>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.State, AppLinkLinkState.Revoked)));

        (await IsSignedInAsync(_ownCookie)).ShouldBeFalse();
        using var login = await _linked.PostAsync("/api/session/login", new { password = AuthTestHost.Password });
        (await IsSignedInAsync(AuthTestHost.SessionCookie(login))).ShouldBeTrue();
    }

    [Test]
    public async Task Disconnecting_here_ends_derived_sessions_only()
    {
        var cookie = await SignInAsync();
        await WithLinkedAsync(context => context.Set<AppLinkSource>().ExecuteDeleteAsync());

        (await IsSignedInAsync(cookie)).ShouldBeFalse();
        (await IsSignedInAsync(_ownCookie)).ShouldBeTrue();
    }

    [Test]
    public async Task Signed_out_everywhere_at_the_source_ends_every_older_session_also_the_own_password_one()
    {
        var derived = await SignInAsync();
        _time.Advance(SignInLimits.StatusInterval);
        _sessions.SignedOutEverywhereUtc = Now();
        _time.Advance(TimeSpan.FromSeconds(30));
        using var login = await _linked.PostAsync("/api/session/login", new { password = AuthTestHost.Password });
        var newer = AuthTestHost.SessionCookie(login);

        (await IsSignedInAsync(_ownCookie)).ShouldBeFalse();
        (await IsSignedInAsync(derived)).ShouldBeFalse();
        (await IsSignedInAsync(newer)).ShouldBeTrue();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Without_an_answer_a_derived_session_holds_48_hours_and_the_own_password_session_holds(bool unreadable)
    {
        var cookie = await SignInAsync();
        _wire.Instead = unreadable
            ? _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("nonsense") }
            : _ => throw new HttpRequestException("off");

        _time.Advance(TimeSpan.FromHours(47));
        (await IsSignedInAsync(cookie)).ShouldBeTrue();
        (await IsSignedInAsync(_ownCookie)).ShouldBeTrue();
        _time.Advance(TimeSpan.FromHours(1));

        (await IsSignedInAsync(cookie)).ShouldBeFalse();
        (await IsSignedInAsync(_ownCookie)).ShouldBeTrue();
    }

    [Test]
    public async Task A_house_that_cannot_be_reached_leaves_the_session_of_an_emergency_link()
    {
        _wire.Instead = _ => throw new HttpRequestException("off");
        var cookie = await OpenWithEmergencyLinkAsync();

        _time.Advance(TimeSpan.FromHours(3));

        (await IsSignedInAsync(cookie)).ShouldBeTrue();
    }

    [Test]
    public async Task A_house_that_answers_again_and_knows_nothing_against_it_leaves_the_session_of_an_emergency_link()
    {
        _wire.Instead = _ => throw new HttpRequestException("off");
        var cookie = await OpenWithEmergencyLinkAsync();
        _wire.Instead = null;

        _time.Advance(SignInLimits.StatusInterval);

        (await IsSignedInAsync(cookie)).ShouldBeTrue();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Signed_out_everywhere_at_the_house_reaches_the_session_of_an_emergency_link(bool beforeItsUse)
    {
        _wire.Instead = _ => throw new HttpRequestException("off");
        var value = await EmergencyLinkAsync();
        _time.Advance(TimeSpan.FromMinutes(1));
        if (beforeItsUse)
        {
            _sessions.SignedOutEverywhereUtc = Now();
            _time.Advance(TimeSpan.FromMinutes(1));
        }

        var cookie = await UseEmergencyLinkAsync(value);
        _time.Advance(TimeSpan.FromMinutes(1));
        if (!beforeItsUse)
        {
            _sessions.SignedOutEverywhereUtc = Now();
        }

        (await IsSignedInAsync(cookie)).ShouldBeTrue("the house is off");
        _wire.Instead = null;
        _time.Advance(SignInLimits.StatusInterval);

        (await IsSignedInAsync(cookie)).ShouldBeFalse();
    }

    [Test]
    public async Task A_link_revoked_at_the_house_ends_the_session_of_an_emergency_link_and_a_new_one_works()
    {
        _wire.Instead = _ => throw new HttpRequestException("off");
        var cookie = await OpenWithEmergencyLinkAsync();
        await WithSourceAsync(context => context.Set<AppLinkClient>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.State, AppLinkClientState.Revoked)));
        _wire.Instead = null;
        _time.Advance(SignInLimits.StatusInterval);

        (await IsSignedInAsync(cookie)).ShouldBeFalse();

        var next = await OpenWithEmergencyLinkAsync();
        _time.Advance(SignInLimits.StatusInterval);
        (await IsSignedInAsync(next)).ShouldBeTrue();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_sign_in_at_the_house_takes_the_place_of_the_session_of_an_emergency_link(bool restricted)
    {
        var emergency = await OpenWithEmergencyLinkAsync();
        _sessions.Living[SourceSession] = new SignInSourceSession(SourceSession, restricted, Now() + TimeSpan.FromDays(6), Now());
        var attempt = await StartAsync();
        var release = await ApproveAsync(attempt.Request);

        using var response = await FinishResponseAsync(attempt.AttemptId, release, attempt.Cookie + "; " + emergency);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var own = AuthTestHost.SessionCookie(response);
        (await SignedInViaAsync(own)).ShouldBe("Source");
        ((await StateAsync(own)).TryGetProperty("recoveryRestricted", out var state) && state.GetBoolean()).ShouldBe(restricted);
        (await IsSignedInAsync(emergency)).ShouldBeFalse();
    }

    private async Task<string> OpenWithEmergencyLinkAsync() => await UseEmergencyLinkAsync(await EmergencyLinkAsync());

    private async Task<string> EmergencyLinkAsync()
    {
        await WithLinkedAsync(async (_, services) =>
            await services.GetRequiredService<IOwnerAccountRepository>().MarkSignInAtHouseAsync(Now()));
        var output = new StringWriter();
        var error = new StringWriter();
        (await KcOwnerCommandLine.RunAsync(
            _linked.App.Services, [KcOwnerCommandLine.EmergencyLinkSwitch], output, error, outputIsTerminal: true)).ShouldBe(0, error.ToString());
        return output.ToString().Trim().Split(EmergencyLinkRules.Fragment)[1];
    }

    private async Task<string> UseEmergencyLinkAsync(string value)
    {
        using var response = await _linked.PostAsync("/" + SignInRoutes.Once, new { value });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return AuthTestHost.SessionCookie(response);
    }

    [Test]
    public async Task A_used_derived_session_counts_at_the_source()
    {
        var cookie = await SignInAsync();
        _time.Advance(SignInLimits.StatusInterval);

        (await IsSignedInAsync(cookie)).ShouldBeTrue();

        _sessions.Used.ShouldBe([SourceSession]);
    }

    [Test]
    public async Task Sign_out_here_ends_the_source_session_and_nothing_signs_back_in()
    {
        var cookie = await SignInAsync();

        using var logout = await _linked.PostAsync("/api/session/logout", cookie: cookie);

        logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _sessions.Ended.ShouldBe([SourceSession]);
        var next = await StartAsync();
        (await ApproveStatusAsync(next.Request)).Status.ShouldBe(SignInApproveStatuses.SignedOut);
    }

    [Test]
    public async Task Sign_out_with_the_source_off_is_delivered_later_and_blocks_start_until_then()
    {
        var cookie = await SignInAsync();
        _wire.Instead = _ => throw new HttpRequestException("off");

        using var logout = await _linked.PostAsync("/api/session/logout", cookie: cookie);
        (await IsSignedInAsync(cookie)).ShouldBeFalse();
        (await RefusalAsync()).ShouldBe(SignInStartReasons.SignOutPending);
        _wire.Instead = null;
        await StartAsync();

        _sessions.Ended.ShouldBe([SourceSession]);
    }

    [Test]
    public async Task The_minute_round_delivers_a_pending_sign_out_without_any_request()
    {
        var cookie = await SignInAsync();
        _wire.Instead = _ => throw new HttpRequestException("off");
        using var logout = await _linked.PostAsync("/api/session/logout", cookie: cookie);
        _wire.Instead = null;

        for (var round = 0; round < 100 && _sessions.Ended.Count == 0; round++)
        {
            _time.Advance(SignInLimits.StatusInterval);
            await Task.Delay(50);
        }

        _sessions.Ended.ShouldBe([SourceSession]);
    }

    [Test]
    public async Task A_sign_out_between_the_yes_and_finish_opens_nothing()
    {
        var attempt = await StartAsync();
        var release = await ApproveAsync(attempt.Request);

        using var logout = await _linked.PostAsync("/api/session/logout", cookie: _ownCookie);

        (await FinishAsync(attempt.AttemptId, release, attempt.Cookie)).ShouldBe(HttpStatusCode.Conflict);
        (await CountDerivedAsync()).ShouldBe(0);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_sign_out_that_arrives_while_finish_runs_wins(bool withSession)
    {
        var attempt = await StartAsync();
        var release = await ApproveAsync(attempt.Request);
        var browser = withSession ? attempt.Cookie + "; " + _ownCookie : attempt.Cookie;
        _wire.Before = async request =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("collect", StringComparison.Ordinal))
            {
                using var logout = await _linked.PostAsync("/api/session/logout", cookie: browser);
                logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);
            }
        };

        (await FinishAsync(attempt.AttemptId, release, attempt.Cookie)).ShouldBe(HttpStatusCode.Conflict);

        (await CountDerivedAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_sign_out_sent_before_the_finish_answer_arrived_ends_the_session_it_opened()
    {
        var attempt = await StartAsync();
        var release = await ApproveAsync(attempt.Request);
        using var finished = await FinishResponseAsync(attempt.AttemptId, release, attempt.Cookie);
        var cookie = AuthTestHost.SessionCookie(finished);

        using var logout = await _linked.PostAsync("/api/session/logout", cookie: attempt.Cookie);

        logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await IsSignedInAsync(cookie)).ShouldBeFalse();
        _sessions.Ended.ShouldBe([SourceSession]);
        (await IsSignedInAsync(_ownCookie)).ShouldBeTrue();
    }

    [Test]
    public async Task No_secret_of_a_sign_in_reaches_a_log_line_or_the_database_in_clear()
    {
        var attempt = await StartAsync();
        var release = await ApproveAsync(attempt.Request);
        using var finished = await FinishResponseAsync(attempt.AttemptId, release, attempt.Cookie);
        var cookie = AuthTestHost.SessionCookie(finished);
        _time.Advance(SignInLimits.StatusInterval);
        (await IsSignedInAsync(cookie)).ShouldBeTrue();
        var verifier = attempt.Cookie[(attempt.Cookie.IndexOf('=') + 1)..];

        SecretLeakScan.FindLeak(
            [], [("verifier", verifier), ("release value", release), ("link token", _link.Token)], [], _logs.Entries).ShouldBeNull();
    }

    [Test]
    public async Task A_pending_sign_out_dated_in_the_future_is_sent_not_dropped()
    {
        var cookie = await SignInAsync();
        _wire.Instead = _ => throw new HttpRequestException("off");
        using var logout = await _linked.PostAsync("/api/session/logout", cookie: cookie);
        var ahead = Now().AddDays(30);
        await WithLinkedAsync(context => context.Set<SignInPendingSignOff>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.CreatedUtc, ahead)));
        _wire.Instead = null;

        await StartAsync();

        _sessions.Ended.ShouldBe([SourceSession]);
    }

    [Test]
    public async Task A_sign_out_while_start_asks_the_source_leaves_no_attempt()
    {
        _wire.Before = async request =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("status", StringComparison.Ordinal))
            {
                using var logout = await _linked.PostAsync("/api/session/logout", cookie: _ownCookie);
                logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);
            }
        };

        (await RefusalAsync()).ShouldBe(SignInStartReasons.SignOutPending);
    }

    [Test]
    public async Task Finish_is_refused_while_a_sign_out_is_unconfirmed()
    {
        await SignInAsync();
        var attempt = await StartAsync();
        var release = await ApproveAsync(attempt.Request);
        await WithLinkedAsync(async context =>
        {
            var row = await context.Set<SignInDerivedSession>().AsNoTracking().SingleAsync();
            context.Add(new SignInPendingSignOff
            {
                Id = Guid.NewGuid(), LinkId = row.LinkId, AttemptId = row.AttemptId, Kind = row.Kind,
                ProtectedReference = row.ProtectedReference, CreatedUtc = Now(),
            });
            await context.SaveChangesAsync();
        });
        _wire.Before = request => request.RequestUri!.AbsolutePath.EndsWith("sign-off", StringComparison.Ordinal)
            ? throw new HttpRequestException("off")
            : Task.CompletedTask;

        (await FinishAsync(attempt.AttemptId, release, attempt.Cookie)).ShouldBe(HttpStatusCode.Conflict);

        (await CountDerivedAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_background_request_is_not_a_use_and_does_not_swallow_a_real_one()
    {
        var cookie = await SignInAsync();
        _time.Advance(SignInLimits.StatusInterval);
        await BackgroundAsync(cookie);
        _sessions.Used.ShouldBeEmpty();

        _time.Advance(TimeSpan.FromSeconds(10));
        (await IsSignedInAsync(cookie)).ShouldBeTrue();
        _sessions.Used.ShouldBeEmpty();
        _time.Advance(SignInLimits.StatusInterval);
        await BackgroundAsync(cookie);
        _sessions.Used.ShouldBe([SourceSession]);

        _time.Advance(SignInLimits.StatusInterval);
        await BackgroundAsync(cookie);
        _sessions.Used.ShouldBe([SourceSession]);
    }

    [Test]
    public async Task A_derived_session_whose_row_is_gone_ends()
    {
        var cookie = await SignInAsync();
        await WithLinkedAsync(context => context.Set<SignInDerivedSession>().ExecuteDeleteAsync());

        (await IsSignedInAsync(cookie)).ShouldBeFalse();
        (await IsSignedInAsync(_ownCookie)).ShouldBeTrue();
    }

    [Test]
    public async Task A_revocation_drops_the_attempts_at_once_and_waits_for_a_running_finish()
    {
        var attempt = await StartAsync();
        var attempts = _linked.App.Services.GetRequiredService<SignInAttemptStore>();
        await using var scope = _linked.App.Services.CreateAsyncScope();
        var keeper = scope.ServiceProvider.GetRequiredService<SignInSessionKeeper>();
        Task revocation;
        using (await attempts.EnterAsync(CancellationToken.None))
        {
            revocation = Task.Run(() => keeper.LinkRevokedAsync(_link.Id));
            for (var round = 0; round < 100 && attempts.Find(attempt.AttemptId, Now()) is not null; round++)
            {
                await Task.Delay(50);
            }

            await Task.Delay(200);
            attempts.Find(attempt.AttemptId, Now()).ShouldBeNull();
            revocation.IsCompleted.ShouldBeFalse();
        }

        await revocation;
        (await IsSignedInAsync(_ownCookie)).ShouldBeFalse();
    }

    [Test]
    public async Task Start_deletes_the_attempt_cookies_that_belong_to_nothing_and_keeps_the_others()
    {
        var open = await StartAsync();
        var name = open.Cookie[..open.Cookie.IndexOf('=')];
        var stale = name[..^32] + Guid.NewGuid().ToString("N");

        using var response = await _linked.PostAsync(SignInRoutes.Start, cookie: open.Cookie + "; " + stale + "=old");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var set = response.Headers.GetValues(HeaderNames.SetCookie).ToList();
        set.ShouldContain(value => value.StartsWith(stale + "=;", StringComparison.Ordinal));
        set.ShouldNotContain(value => value.StartsWith(name + "=", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_sign_out_looks_at_every_attempt_cookie()
    {
        var open = await StartAsync();
        var prefix = open.Cookie[..(open.Cookie.IndexOf('=') - 32)];
        var cookies = Enumerable.Range(0, SignInLimits.MaxOpenAttempts + 2)
            .Select(_ => prefix + Guid.NewGuid().ToString("N") + "=x");

        using var logout = await _linked.PostAsync("/api/session/logout", cookie: string.Join("; ", cookies));

        logout.Headers.GetValues(HeaderNames.SetCookie)
            .Count(value => value.StartsWith(prefix, StringComparison.Ordinal)).ShouldBe(SignInLimits.MaxOpenAttempts + 2);
    }

    [Test]
    public async Task Two_apps_on_one_host_leave_each_others_attempt_cookies_alone()
    {
        var open = await StartAsync();
        var foreign = $"kc_signin_{Guid.NewGuid():N}_{Guid.NewGuid():N}";
        open.Cookie.ShouldStartWith($"kc_signin_{_link.Id:N}_{open.AttemptId:N}=");

        using var start = await _linked.PostAsync(SignInRoutes.Start, cookie: foreign + "=x");
        using var logout = await _linked.PostAsync("/api/session/logout", cookie: open.Cookie + "; " + foreign + "=x");

        start.StatusCode.ShouldBe(HttpStatusCode.OK);
        var set = start.Headers.GetValues(HeaderNames.SetCookie).Concat(logout.Headers.GetValues(HeaderNames.SetCookie)).ToList();
        var own = open.Cookie[..open.Cookie.IndexOf('=')] + "=;";
        set.ShouldContain(value => value.StartsWith(own, StringComparison.Ordinal));
        set.ShouldNotContain(value => value.StartsWith(foreign, StringComparison.Ordinal));
    }

    [Test]
    public async Task The_attempt_cookie_is_out_of_reach_of_scripts_and_of_other_sites()
    {
        using var start = await _linked.PostAsync(SignInRoutes.Start);

        var cookie = start.Headers.GetValues(HeaderNames.SetCookie).Single();
        cookie.ShouldContain("httponly", Case.Insensitive);
        cookie.ShouldContain("samesite=strict", Case.Insensitive);
        cookie.ShouldNotContain("domain=", Case.Insensitive);
    }

    [Test]
    public async Task Without_a_link_no_attempt_cookie_is_touched()
    {
        var open = await StartAsync();
        await WithLinkedAsync(context => context.Set<AppLinkSource>().ExecuteDeleteAsync());

        using var start = await _linked.PostAsync(SignInRoutes.Start, cookie: open.Cookie);

        start.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        start.Headers.Contains(HeaderNames.SetCookie).ShouldBeFalse();
    }

    [Test]
    public async Task The_house_page_comes_from_the_own_link_and_ignores_everything_the_request_says()
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, SignInRoutes.Start + "?housePage=http%3A%2F%2Felsewhere.example%2Fallow")
        {
            Content = JsonContent.Create(new { housePage = "http://elsewhere.example/allow", sourceAddress = "http://elsewhere.example" }),
        };
        message.Headers.Add("Sec-Fetch-Site", "same-origin");
        message.Headers.Add("X-Forwarded-Host", "elsewhere.example");
        message.Headers.Host = "127.0.0.1:9999";
        message.Headers.Referrer = new Uri("http://elsewhere.example/allow");

        using var response = await _linked.Client.SendAsync(message);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<SignInStartAnswer>())!.HousePage.ShouldBe("http://localhost/allow");
    }

    [Test]
    public async Task Nobody_is_sent_to_a_house_that_gave_no_sealed_yes_just_now()
    {
        HttpResponseMessage[] answers =
        [
            new(HttpStatusCode.OK) { Content = new StringContent("{\"state\":\"alive\"}") },
            new(HttpStatusCode.NotFound), new(HttpStatusCode.ServiceUnavailable), new(HttpStatusCode.Unauthorized),
        ];
        foreach (var answer in answers)
        {
            _wire.Instead = _ => answer;
            using var response = await _linked.PostAsync(SignInRoutes.Start);

            response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await response.Content.ReadAsStringAsync()).ShouldNotContain("housePage");
            response.Headers.Contains(HeaderNames.SetCookie).ShouldBeFalse();
        }
    }

    [Test]
    public async Task After_an_unreachable_house_the_same_finish_can_be_sent_again()
    {
        var attempt = await StartAsync();
        var release = await ApproveAsync(attempt.Request);
        _wire.Instead = _ => throw new HttpRequestException("off");
        await ShouldNotFinishAsync(attempt, release, SignInFinishReasons.Unreachable);
        _wire.Instead = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };
        await ShouldNotFinishAsync(attempt, release, SignInFinishReasons.Unreachable);
        _wire.Instead = null;

        (await FinishAsync(attempt.AttemptId, release, attempt.Cookie)).ShouldBe(HttpStatusCode.NoContent);

        await ShouldNotFinishAsync(attempt, release, SignInFinishReasons.StartAgain);
    }

    [Test]
    public async Task Whatever_else_is_wrong_finish_says_start_again_only()
    {
        var mine = await StartAsync();
        var other = await StartAsync();
        var release = await ApproveAsync(mine.Request);

        await ShouldNotFinishAsync(mine with { Cookie = other.Cookie }, release, SignInFinishReasons.StartAgain);
        await ShouldNotFinishAsync(mine with { AttemptId = Guid.NewGuid() }, release, SignInFinishReasons.StartAgain);
        await ShouldNotFinishAsync(other, release, SignInFinishReasons.StartAgain);
        await ShouldNotFinishAsync(mine, SignInReleaseValue.Create().Format(), SignInFinishReasons.StartAgain);
        await ShouldNotFinishAsync(mine, "nonsense", SignInFinishReasons.StartAgain);
        _time.Advance(SignInLimits.ApprovalLifetime);
        await ShouldNotFinishAsync(mine, release, SignInFinishReasons.StartAgain);
        _time.Advance(SignInLimits.AttemptLifetime);
        await ShouldNotFinishAsync(mine, release, SignInFinishReasons.StartAgain);
        (await CountDerivedAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_link_ended_at_the_house_or_noted_here_is_said_at_finish()
    {
        var told = await StartAsync();
        var release = await ApproveAsync(told.Request);
        await WithSourceAsync(context => context.Set<AppLinkClient>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.State, AppLinkClientState.Revoked)));

        await ShouldNotFinishAsync(told, release, SignInFinishReasons.LinkEnded);
        (await RefusalAsync()).ShouldBe(SignInStartReasons.LinkEnded);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Also_with_a_session_finish_checks_cookie_attempt_and_link_first(bool ended)
    {
        var attempt = await StartAsync();
        var release = await ApproveAsync(attempt.Request);

        await ShouldNotFinishAsync(attempt with { Cookie = _ownCookie }, release, SignInFinishReasons.StartAgain);
        await ShouldNotFinishAsync(
            attempt with { AttemptId = Guid.NewGuid(), Cookie = attempt.Cookie + "; " + _ownCookie }, release, SignInFinishReasons.StartAgain);
        var otherLink = Guid.NewGuid();
        await WithLinkedAsync(context => ended
            ? context.Set<AppLinkSource>().ExecuteUpdateAsync(set => set.SetProperty(row => row.State, AppLinkLinkState.Revoked))
            : context.Set<AppLinkSource>().ExecuteUpdateAsync(set => set.SetProperty(row => row.LinkId, otherLink)));

        await ShouldNotFinishAsync(
            attempt with { Cookie = attempt.Cookie + "; " + _ownCookie }, release,
            ended ? SignInFinishReasons.LinkEnded : SignInFinishReasons.StartAgain);
    }

    [Test]
    public async Task Two_finishes_at_once_open_one_session()
    {
        var attempt = await StartAsync();
        var release = await ApproveAsync(attempt.Request);
        var waiting = 0;
        var both = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _wire.Before = async request =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("collect", StringComparison.Ordinal))
            {
                if (Interlocked.Increment(ref waiting) == 2)
                {
                    both.SetResult();
                }

                await both.Task.WaitAsync(TimeSpan.FromSeconds(10));
            }
        };

        var statuses = await Task.WhenAll(
            FinishAsync(attempt.AttemptId, release, attempt.Cookie), FinishAsync(attempt.AttemptId, release, attempt.Cookie));

        waiting.ShouldBe(2);
        statuses.ShouldBe([HttpStatusCode.NoContent, HttpStatusCode.Conflict], ignoreOrder: true);
        (await CountDerivedAsync()).ShouldBe(1);
    }

    [Test]
    public async Task Two_browsers_that_come_from_the_house_at_once_both_get_in_and_the_own_sign_in_ends_once()
    {
        await MarkAtHouseAsync();
        var before = await OwnerAsync();
        var first = await StartAsync();
        var firstRelease = await ApproveAsync(first.Request);
        var second = await StartAsync();
        var secondRelease = await ApproveAsync(second.Request);
        HoldUntilBothCollect();

        var answers = await Task.WhenAll(
            FinishResponseAsync(first.AttemptId, firstRelease, first.Cookie), FinishResponseAsync(second.AttemptId, secondRelease, second.Cookie));

        foreach (var answer in answers)
        {
            answer.StatusCode.ShouldBe(HttpStatusCode.NoContent);
            (await SignedInViaAsync(AuthTestHost.SessionCookie(answer))).ShouldBe("Source");
            answer.Dispose();
        }

        var after = await OwnerAsync();
        after.PasswordHash.ShouldBeEmpty();
        after.CredentialVersion.ShouldBe(before.CredentialVersion + 1);
    }

    [Test]
    public async Task The_first_sign_in_from_the_house_ends_the_own_sessions_and_leaves_tokens_and_devices()
    {
        await MarkAtHouseAsync();
        await WithLinkedAsync(async context =>
        {
            context.Add(new McpAccessToken
            {
                Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Label = "tool", TokenHash = new string('a', 64), DisplaySuffix = "aaaa",
                CreatedUtc = Now(), ExpiresUtc = Now().AddDays(30),
            });
            context.Add(new PairedDevice
            {
                Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Name = "phone", TokenHash = new string('b', 64), DisplaySuffix = "bbbb",
                Scope = KcDevicesOptionsTests.ValidScope, CreatedUtc = Now(),
            });
            await context.SaveChangesAsync();
        });

        var cookie = await SignInAsync();

        _time.Advance(SignInLimits.StatusInterval);
        (await IsSignedInAsync(cookie)).ShouldBeTrue();
        await WithLinkedAsync(async context =>
        {
            (await context.Set<OwnerSession>().AsNoTracking().SingleAsync(session => session.RevokedUtc == null))
                .AuthMethod.ShouldBe(OwnerAuthMethod.Linked);
            (await context.Set<McpAccessToken>().AsNoTracking().SingleAsync()).RevokedUtc.ShouldBeNull();
            (await context.Set<PairedDevice>().AsNoTracking().SingleAsync()).RevokedUtc.ShouldBeNull();
            (await context.Set<AppLinkSource>().AsNoTracking().SingleAsync()).State.ShouldBe(AppLinkLinkState.Active);
        });
    }

    [Test]
    public async Task An_app_with_a_door_of_its_own_keeps_its_password_when_the_source_signs_in()
    {
        await SignInAsync();

        (await IsSignedInAsync(_ownCookie)).ShouldBeTrue();
        using var login = await _linked.PostAsync("/api/session/login", new { password = AuthTestHost.Password });
        login.IsSuccessStatusCode.ShouldBeTrue();
    }

    private Task MarkAtHouseAsync() => WithLinkedAsync(async (_, services) =>
        await services.GetRequiredService<IOwnerAccountRepository>().MarkSignInAtHouseAsync(Now()));

    private async Task<OwnerAccount> OwnerAsync()
    {
        OwnerAccount? owner = null;
        await WithLinkedAsync(async context => owner = await context.Set<OwnerAccount>().AsNoTracking().SingleAsync());
        return owner!;
    }

    // Both have read the owner before either of them stores its session.
    private void HoldUntilBothCollect()
    {
        var waiting = 0;
        var both = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _wire.Before = async request =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("collect", StringComparison.Ordinal))
            {
                if (Interlocked.Increment(ref waiting) == 2)
                {
                    both.SetResult();
                }

                await both.Task.WaitAsync(TimeSpan.FromSeconds(10));
            }
        };
    }

    [TestCase(SignInRoutes.Start)]
    [TestCase(SignInRoutes.Finish)]
    public async Task A_page_of_another_origin_can_neither_start_nor_finish(string route)
    {
        var attempt = await StartAsync();
        var release = await ApproveAsync(attempt.Request);
        foreach (var (header, value) in new[] { ("Origin", "http://elsewhere.example"), ("Sec-Fetch-Site", "cross-site"), ("Sec-Fetch-Site", "same-site") })
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, route)
            {
                Content = JsonContent.Create(new { attemptId = attempt.AttemptId, release }),
            };
            message.Headers.Add(header, value);
            message.Headers.Add(HeaderNames.Cookie, attempt.Cookie);
            using var response = await _linked.Client.SendAsync(message);

            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            response.Headers.Contains(HeaderNames.SetCookie).ShouldBeFalse();
        }
    }

    // The house's page takes the attempt from the request, and it comes back in the address exactly so.
    [Test]
    public async Task The_attempt_as_the_request_names_it_finishes_the_whole_way()
    {
        var attempt = await StartAsync();
        var named = attempt.Request.Split('.')[2];
        var release = await ApproveAsync(attempt.Request);

        using var response = await FinishWithAsync(new { attemptId = named, release }, attempt.Cookie);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await IsSignedInAsync(AuthTestHost.SessionCookie(response))).ShouldBeTrue();
    }

    [Test]
    public async Task Start_names_the_attempt_as_the_request_does()
    {
        using var response = await _linked.PostAsync(SignInRoutes.Start);
        var answer = await response.Content.ReadFromJsonAsync<JsonElement>();

        answer.GetProperty("attemptId").GetString().ShouldBe(answer.GetProperty("request").GetString()!.Split('.')[2]);
    }

    [Test]
    public async Task The_attempt_with_hyphens_still_finishes()
    {
        var attempt = await StartAsync();
        var release = await ApproveAsync(attempt.Request);

        using var response = await FinishWithAsync(new { attemptId = attempt.AttemptId.ToString("D"), release }, attempt.Cookie);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Any_other_form_of_the_attempt_starts_again_and_uses_nothing_up()
    {
        var attempt = await StartAsync();
        var release = await ApproveAsync(attempt.Request);
        var plain = attempt.AttemptId.ToString("N");
        object?[] others =
        [
            attempt.AttemptId.ToString("B"), attempt.AttemptId.ToString("P"), " " + plain, plain + " ", plain[1..], plain + "0", string.Empty,
            "x" + plain[1..], "A" + plain[1..], attempt.AttemptId.ToString("D").Insert(3, "-"), "-" + plain, Guid.Empty.ToString("N"), null, 7, true, new[] { plain }, new { plain },
        ];

        foreach (var attemptId in others)
        {
            using var refused = await FinishWithAsync(new { attemptId, release }, attempt.Cookie);
            refused.StatusCode.ShouldBe(HttpStatusCode.Conflict, attemptId?.ToString());
            (await refused.Content.ReadAsStringAsync()).ShouldBe("{\"reason\":\"start-again\"}");
        }

        using var missing = await FinishWithAsync(new { release }, attempt.Cookie);
        missing.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await FinishAsync(attempt.AttemptId, release, attempt.Cookie)).ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task An_app_with_a_door_of_its_own_asks_for_no_proof_and_a_house_without_the_option_gives_none()
    {
        using var start = await _linked.PostAsync("/api/app-link/sign-in/fresh/start", cookie: _ownCookie);
        using var approve = await _source.GetTestClient().PostAsJsonAsync("/api/app-link/sign-in/approve-fresh", new { request = "x" });

        start.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        start.Headers.Contains(HeaderNames.SetCookie).ShouldBeFalse();
        approve.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task No_secret_of_a_finish_that_fails_reaches_a_log_line_or_the_answer()
    {
        var attempt = await StartAsync();
        var release = await ApproveAsync(attempt.Request);
        var verifier = attempt.Cookie[(attempt.Cookie.IndexOf('=') + 1)..];
        _wire.Instead = _ => throw new HttpRequestException("off");
        using var unreachable = await FinishResponseAsync(attempt.AttemptId, release, attempt.Cookie);
        _wire.Instead = null;
        _time.Advance(SignInLimits.ApprovalLifetime);
        using var late = await FinishResponseAsync(attempt.AttemptId, release, attempt.Cookie);

        (await unreachable.Content.ReadAsStringAsync()).ShouldBe("{\"reason\":\"unreachable\"}");
        (await late.Content.ReadAsStringAsync()).ShouldBe("{\"reason\":\"start-again\"}");
        SecretLeakScan.FindLeak(
            [], [("verifier", verifier), ("release value", release), ("request", attempt.Request)], [], _logs.Entries).ShouldBeNull();
    }

    private async Task ShouldNotFinishAsync(SignInAttemptAnswer attempt, string release, string reason)
    {
        using var response = await FinishResponseAsync(attempt.AttemptId, release, attempt.Cookie);
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadFromJsonAsync<SignInRefusal>())!.Reason.ShouldBe(reason);
        response.Headers.Contains(HeaderNames.SetCookie).ShouldBeFalse();
    }

    private async Task BackgroundAsync(string cookie)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/session");
        request.Headers.Add("Sec-Fetch-Site", "same-origin");
        request.Headers.Add(HeaderNames.Cookie, cookie);
        request.Headers.Add(KcBackgroundRequest.HeaderName, "1");
        using var response = await _linked.Client.SendAsync(request);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("state").GetString().ShouldBe("SignedIn");
    }

    private DateTime Now() => _time.GetUtcNow().UtcDateTime;

    private void SourceLives(TimeSpan remaining) =>
        _sessions.Living[SourceSession] = new SignInSourceSession(SourceSession, false, Now() + remaining);

    private Task ConnectAsync() =>
        WithLinkedAsync(async (context, services) =>
        {
            var protector = services.GetRequiredService<AppLinkSecretProtector>();
            context.Add(new AppLinkSource
            {
                Id = AppLinkSource.SingleId,
                LinkId = _link.Id,
                SourceAddress = SourceAddress,
                SourceName = "Example Source",
                ProtectedToken = protector.Protect(Encoding.UTF8.GetBytes(_link.Token)),
                ProtectedLinkKey = protector.Protect(_link.Key),
                State = AppLinkLinkState.Active,
            });
            await context.SaveChangesAsync();
        });

    private async Task WithLinkedAsync(Func<SignInLinkedTestDbContext, IServiceProvider, Task> action)
    {
        await using var scope = _linked.App.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<SignInLinkedTestDbContext>(), scope.ServiceProvider);
    }

    private Task WithLinkedAsync(Func<SignInLinkedTestDbContext, Task> action) =>
        WithLinkedAsync((context, _) => action(context));

    private async Task WithSourceAsync(Func<SignInSourceTestDbContext, Task> action)
    {
        await using var scope = _source.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<SignInSourceTestDbContext>());
    }

    private Task SetSectionsAsync(string sections) =>
        WithSourceAsync(context => context.Set<AppLinkClient>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.AllowedSections, sections)));

    private async Task<OwnerSession> DerivedRowAsync()
    {
        OwnerSession? session = null;
        await WithLinkedAsync(async context => session = await context.Set<OwnerSession>().AsNoTracking()
            .SingleAsync(row => context.Set<SignInDerivedSession>().Any(mark => mark.SessionId == row.Id)));
        return session!;
    }

    private async Task<int> CountDerivedAsync()
    {
        var count = 0;
        await WithLinkedAsync(async context => count = await context.Set<SignInDerivedSession>().CountAsync());
        return count;
    }

    private async Task<SignInAttemptAnswer> StartAsync()
    {
        using var response = await _linked.PostAsync(SignInRoutes.Start);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var answer = (await response.Content.ReadFromJsonAsync<SignInStartAnswer>())!;
        var cookie = response.Headers.GetValues(HeaderNames.SetCookie).Single().Split(';')[0];
        return new SignInAttemptAnswer(answer.AttemptId, answer.Request, cookie, answer.HousePage);
    }

    private async Task<string?> RefusalAsync()
    {
        using var response = await _linked.PostAsync(SignInRoutes.Start);
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        return (await response.Content.ReadFromJsonAsync<SignInRefusal>())!.Reason;
    }

    private async Task<SignInApproveAnswer> ApproveStatusAsync(string request)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, SignInRoutes.Approve)
        {
            Content = JsonContent.Create(new { request, way = "browser" }),
        };
        message.Headers.Add(FakeSignInSessions.Header, SourceSession);
        using var response = await _source.GetTestClient().SendAsync(message);
        return (await response.Content.ReadFromJsonAsync<SignInApproveAnswer>())!;
    }

    private async Task<string> ApproveAsync(string request)
    {
        var answer = await ApproveStatusAsync(request);
        answer.Status.ShouldBe(SignInApproveStatuses.Done);
        return answer.Release!;
    }

    private Task<HttpResponseMessage> FinishWithAsync(object body, string cookie) =>
        _linked.PostAsync(SignInRoutes.Finish, body, cookie);

    private Task<HttpResponseMessage> FinishResponseAsync(Guid attemptId, string release, string? cookie) =>
        _linked.PostAsync(SignInRoutes.Finish, new { attemptId, release }, cookie);

    private async Task<HttpStatusCode> FinishAsync(Guid attemptId, string release, string? cookie)
    {
        using var response = await FinishResponseAsync(attemptId, release, cookie);
        return response.StatusCode;
    }

    private async Task<string> SignInAsync()
    {
        var attempt = await StartAsync();
        var release = await ApproveAsync(attempt.Request);
        using var response = await FinishResponseAsync(attempt.AttemptId, release, attempt.Cookie);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return AuthTestHost.SessionCookie(response);
    }

    private async Task<JsonElement> StateAsync(string cookie)
    {
        using var response = await _linked.GetAsync("/api/session", cookie);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private async Task<bool> IsSignedInAsync(string cookie) =>
        (await StateAsync(cookie)).GetProperty("state").GetString() == "SignedIn";

    private async Task<string?> SignedInViaAsync(string cookie) =>
        (await StateAsync(cookie)).GetProperty("signedInVia").GetString();
}
