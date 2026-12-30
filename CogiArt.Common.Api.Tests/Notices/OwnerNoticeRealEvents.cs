// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Auth.OwnProof;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.AppLink;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Notices;

/// <summary>
/// Produces for real the events that write their own row of the sign-in log, with the owner notices of the library on. Each method
/// prepares what the event needs and then marks the log, so <see cref="NewRowsAsync"/> answers what the event itself wrote.
/// </summary>
internal sealed class OwnerNoticeRealEvents : IAsyncDisposable
{
    private const string NewPassword = "another correct horse battery";
    private const string Origin = "http://localhost:5210";
    private const string RpId = "localhost";
    private const string ProviderId = "openai";
    private const string ProviderKey = "sk-test-shared-0123456789";
    private static readonly DateTimeOffset Start = new(2026, 3, 1, 8, 0, 15, TimeSpan.Zero);

    private readonly ManualTimeProvider _time = new(Start);
    private readonly SoftwarePasskey _passkey = new();
    private HashSet<Guid> _before = [];
    private AuthTestHost? _host;
    private WebApplication? _source;
    private string _cookie = string.Empty;
    private byte[] _secret = [];

    public async ValueTask DisposeAsync()
    {
        _passkey.Dispose();
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }

        if (_source is not null)
        {
            await _source.DisposeAsync();
        }
    }

    internal async Task<List<SignInEvent>> NewRowsAsync() =>
        [.. (await LogAsync()).Where(entry => !_before.Contains(entry.Id))];

    internal async Task ChangePasswordAsync()
    {
        await StartOwnerAsync();
        await MarkAsync();

        await ShouldBeAsync(
            await _host!.PostAsync("/api/session/password", new { currentPassword = AuthTestHost.Password, newPassword = NewPassword }, _cookie),
            HttpStatusCode.NoContent);
    }

    /// <summary>Both changes of the authenticator: switched on, then removed.</summary>
    internal async Task SwitchAuthenticatorOnAndOffAsync()
    {
        await StartOwnerAsync();
        await MarkAsync();

        await EnrolAsync();
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        await ShouldBeAsync(await _host!.PostAsync("/api/session/totp/disable", new { code = Code() }, _cookie), HttpStatusCode.NoContent);
    }

    internal async Task RenewRecoveryCodesAsync()
    {
        await StartOwnerAsync();
        await EnrolAsync();
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        await MarkAsync();

        await ShouldBeAsync(await _host!.PostAsync("/api/session/recovery-codes", new { currentCode = Code() }, _cookie), HttpStatusCode.OK);
    }

    internal async Task CreateEmergencyLinkAsync()
    {
        await using var context = FullContext();
        await AddOwnerAtHouseAsync(context);
        await MarkAsync();

        await new EmergencyLinkRepository<FullTestDbContext>(context).AddAsync(Link());
    }

    internal async Task UseEmergencyLinkAsync()
    {
        await using var context = FullContext();
        await AddOwnerAtHouseAsync(context);
        var links = new EmergencyLinkRepository<FullTestDbContext>(context);
        var link = Link();
        await links.AddAsync(link);
        await MarkAsync();

        (await links.UseAsync(link.ValueHash, Session(), atHouseBySetting: false)).ShouldBeTrue();
    }

    internal async Task ConnectAppAsync()
    {
        await StartSourceOwnerAsync();
        await MarkAsync();

        var created = await SendAsync(HttpMethod.Post, "/" + AppLinkRoutes.Codes, new { }, NextPassword());
        var code = (await JsonAsync(created)).GetProperty("code").GetString()!;
        using var linked = _host!.App.GetTestClient();
        await LinkedAppProbe.ConnectAsync(linked, code);
    }

    internal async Task AddPasskeyAsync()
    {
        await StartSourceOwnerAsync();
        await MarkAsync();

        await RegisterPasskeyAsync();
    }

    internal async Task RemovePasskeyAsync()
    {
        await StartSourceOwnerAsync();
        var id = await RegisterPasskeyAsync();
        await MarkAsync();

        await ShouldBeAsync(
            await SendAsync(HttpMethod.Delete, $"/{AuthRoutes.Passkeys}/{id}", null, NextPassword()), HttpStatusCode.NoContent);
    }

    /// <summary>A linked app takes over the providers of its source, which then moves one to another address.</summary>
    internal async Task MoveAiAddressAsync()
    {
        var providers = new FakeSharedProviders();
        providers.Providers.Add(Provider("https://one.example.com/v1/"));
        providers.DefaultModelId = "gpt";
        var source = await AppLinkSourceHost.StartAsync(providers, time: _time);
        _source = source;
        _host = await AuthTestHost.StartAsync<OwnerNoticeLinkedLogTestDbContext>(
            time: _time,
            common: options =>
            {
                options.OwnerNotices.Enabled = true;
                options.Llm.Enabled = true;
                options.Llm.SecretPurpose = "tests.llm.v1";
                options.AppLink.LinkedEnabled = true;
                options.AppLink.SecretPurpose = "tests.app-link.v1";
                options.AppLink.AppName = AppLinkLinkedHost.AppName;
                options.AppLink.CheckInterval = TimeSpan.FromDays(30);
            },
            map: app =>
            {
                app.MapCogiArtCommonLlm((endpoint, _) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName));
                app.MapCogiArtCommonAppLinkLinked(KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, (_, _) => { });
            },
            services: services => services.PostConfigure<HttpClientFactoryOptions>(AppLinkHttpClientNames.Source, options =>
                options.HttpMessageHandlerBuilderActions.Add(
                    builder => builder.PrimaryHandler = new SwitchableSourceHandler(source.GetTestServer().CreateHandler()))));
        _cookie = await _host.SetUpOwnerAsync();
        using var sourceOwner = source.GetTestClient();
        sourceOwner.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
        using var created = await sourceOwner.PostAsync(AppLinkRoutes.Codes, null);
        var code = (await JsonAsync(created)).GetProperty("code").GetString()!;
        await ShouldBeAsync(await _host.PostAsync("/" + AppLinkRoutes.Source, new { code }, _cookie), HttpStatusCode.OK);
        var preview = await JsonAsync(await _host.GetAsync("/" + AppLinkRoutes.SourcePreview, _cookie));
        var contentTag = preview.GetProperty("contentTag").GetString();
        await ShouldBeAsync(await _host.PostAsync("/" + AppLinkRoutes.SourceApply, new { contentTag }, _cookie), HttpStatusCode.OK);
        await MarkAsync();

        providers.Providers[0] = Provider("https://two.example.com/v1/");
        _time.Advance(TimeSpan.FromDays(1));
        await using var scope = _host.App.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppLinkLinkedService>().RefreshAsync(CancellationToken.None);
    }

    private static SharedAiProvider Provider(string address) =>
        FakeSharedProviders.Provider(ProviderId, ProviderKey, address, models: FakeSharedProviders.Model("gpt"));

    private async Task StartOwnerAsync()
    {
        _host = await AuthTestHost.StartAsync<OwnerNoticeAuthTestDbContext>(time: _time, common: options => options.OwnerNotices.Enabled = true);
        _cookie = await _host.SetUpOwnerAsync();
    }

    private async Task EnrolAsync()
    {
        var started = await JsonAsync(await _host!.PostAsync("/api/session/totp/enrolment", new { }, _cookie));
        Base32.TryDecode(started.GetProperty("secret").GetString()!, out _secret!).ShouldBeTrue();
        await ShouldBeAsync(await _host.PostAsync("/api/session/totp", new { code = Code() }, _cookie), HttpStatusCode.OK);
    }

    // With a proof per action every change below is proven with password and code.
    private async Task StartSourceOwnerAsync()
    {
        _host = await AuthTestHost.StartAsync<OwnerNoticeSourceLogTestDbContext>(
            auth =>
            {
                auth.OwnProofPerAction = true;
                auth.PasskeyOrigin = Origin;
            },
            _time,
            common: options =>
            {
                options.OwnerNotices.Enabled = true;
                options.Hosting.Mode = KcHostingMode.Local;
                options.Llm.Enabled = true;
                options.Llm.SecretPurpose = TestHost.TestSecretPurpose;
                options.AppLink.SourceEnabled = true;
                AppLinkSourceHost.Valid(options.AppLink);
            },
            map: app =>
            {
                app.MapCogiArtCommonLlm((endpoint, _) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName));
                app.MapCogiArtCommonAppLinkSource(KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, (_, _) => { });
            },
            services: services => services.WithoutModelInstaller().AddCogiArtCommonLibrarySourcePorts());
        _cookie = await _host.SetUpOwnerAsync();
        var started = await JsonAsync(await SendAsync(HttpMethod.Post, "/api/session/totp/enrolment", new { }, Password(null)));
        Base32.TryDecode(started.GetProperty("secret").GetString()!, out _secret!).ShouldBeTrue();
        await ShouldBeAsync(await SendAsync(HttpMethod.Post, "/api/session/totp", new { code = Code() }), HttpStatusCode.OK);
    }

    private async Task<string> RegisterPasskeyAsync()
    {
        var started = await JsonAsync(await SendAsync(HttpMethod.Post, "/" + AuthRoutes.PasskeyOptions, null, NextPassword()));
        var added = await SendAsync(HttpMethod.Post, "/" + AuthRoutes.Passkeys, new
        {
            challengeId = started.GetProperty("challengeId").GetString(),
            name = "Laptop",
            credential = _passkey.Register(started.GetProperty("options").GetRawText(), Origin, RpId),
        });
        await ShouldBeAsync(added, HttpStatusCode.Created);
        return JsonDocument.Parse(await added.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetString()!;
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body = null, string? proof = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("Sec-Fetch-Site", "same-origin");
        request.Headers.Add(HeaderNames.Cookie, _cookie);
        if (proof is not null)
        {
            request.Headers.TryAddWithoutValidation(HeaderNames.Authorization, proof);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return _host!.Client.SendAsync(request);
    }

    private string Code() => Totp.Code(_secret, Totp.StepAt(_time.GetUtcNow().UtcDateTime));

    // A code works once, so every proof waits for the next one.
    private string NextPassword()
    {
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        return Password(Code());
    }

    private static string Password(string? code) =>
        OwnProofTexts.Scheme + " " + Base64Url.EncodeToString(Encoding.UTF8.GetBytes(
            new JsonObject { ["password"] = AuthTestHost.Password, ["code"] = code }.ToJsonString()));

    private async Task MarkAsync() => _before = [.. (await LogAsync()).Select(entry => entry.Id)];

    private static async Task<List<SignInEvent>> LogAsync()
    {
        await using var context = FullContext();
        return await context.Set<SignInEvent>().AsNoTracking().ToListAsync();
    }

    private static FullTestDbContext FullContext() => new(
        new DbContextOptionsBuilder<FullTestDbContext>().UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options);

    private static async Task AddOwnerAtHouseAsync(DbContext context)
    {
        context.Add(new OwnerAccount
        {
            Id = SingleOwnerId.OwnerId, PasswordHash = string.Empty, SignInAtHouse = true,
            CreatedUtc = Start.UtcDateTime, PasswordChangedUtc = Start.UtcDateTime,
        });
        await context.SaveChangesAsync();
    }

    private static EmergencyLink Link() => new()
    {
        Id = Guid.NewGuid(), ValueHash = "first", CreatedUtc = Start.UtcDateTime,
        ExpiresUtc = Start.UtcDateTime + EmergencyLinkRules.LinkLifetime,
    };

    private static OwnerSession Session() => new()
    {
        Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, CreatedUtc = Start.UtcDateTime, AuthMethod = OwnerAuthMethod.EmergencyLink,
        TokenHash = SignInRandomValue.Hash(SignInRandomValue.Create()), LastSeenUtc = Start.UtcDateTime, AuthenticatedUtc = Start.UtcDateTime,
        IdleExpiresUtc = Start.UtcDateTime.AddHours(1), AbsoluteExpiresUtc = Start.UtcDateTime.AddHours(1),
    };

    private static async Task ShouldBeAsync(HttpResponseMessage answer, HttpStatusCode status) =>
        answer.StatusCode.ShouldBe(status, await answer.Content.ReadAsStringAsync());

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage answer)
    {
        var text = await answer.Content.ReadAsStringAsync();
        answer.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }
}
