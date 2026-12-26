// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Text.Encodings.Web;
using System.Text.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Source;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.OwnProof;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>
/// A source with the library's Auth area, the own proof per action and an owner with an authenticator, and what its page sends. A
/// request with <see cref="NoGuardHeader"/> stands for one the app's write guard refuses.
/// </summary>
internal sealed class SignInProofHouse : IAsyncDisposable
{
    internal const string NoGuardHeader = "X-Test-Refuse";
    private const string Browser = "browser";

    private readonly ManualTimeProvider _time;
    private byte[] _secret = [];

    private SignInProofHouse(AuthTestHost host, ManualTimeProvider time)
    {
        Host = host;
        _time = time;
    }

    internal AuthTestHost Host { get; }

    internal string Cookie { get; private set; } = string.Empty;

    /// <param name="time">The clock</param>
    /// <param name="logs">Receives the log</param>
    /// <param name="offered">Whether the fresh proof is offered</param>
    /// <param name="passkeyOrigin">The address passkeys count for; null for none</param>
    /// <param name="fromThisServer">Every request comes from this computer: a link paired by root answers no other</param>
    internal static async Task<SignInProofHouse> StartAsync(
        ManualTimeProvider time, LogCapture? logs = null, bool offered = true, bool fromThisServer = false, string? passkeyOrigin = null)
    {
        var host = await AuthTestHost.StartAsync<SignInAuthSourceTestDbContext>(
            auth =>
            {
                auth.OwnProofPerAction = true;
                auth.PasskeyOrigin = passkeyOrigin;
            },
            time, logs,
            common: options =>
            {
                options.AppLink.SourceEnabled = true;
                options.AppLink.FreshProofEnabled = offered;
                AppLinkSourceHost.Valid(options.AppLink);
            },
            services: services =>
            {
                services.AddSingleton<ISharedAiProviderReader>(new FakeSharedProviders());
                services.AddSingleton<IAppLinkEvents>(new FakeAppLinkEvents());
                services.AddScoped(provider =>
                    new SignInSourceTestDbContextAccessor(provider.GetRequiredService<SignInAuthSourceTestDbContext>()));
                services.AddCogiArtCommonSignInSource<SignInAuthSourceTestDbContext>();
                if (fromThisServer)
                {
                    services.AddSingleton<IStartupFilter, LoopbackConnectionFilter>();
                }
            },
            map: app =>
            {
                app.MapCogiArtCommonAppLinkSource(KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, (_, _) => { });
                app.MapCogiArtCommonSignInSource((_, _) => { });
                if (offered)
                {
                    app.MapCogiArtCommonSignInFresh(KcAuthOptions.DefaultSchemeName, (endpoint, _) => endpoint.AddEndpointFilter(
                        async (context, next) => context.HttpContext.Request.Headers.ContainsKey(NoGuardHeader)
                            ? Results.StatusCode(StatusCodes.Status418ImATeapot)
                            : await next(context)));
                }
            });
        var house = new SignInProofHouse(host, time);
        house.Cookie = await host.SetUpOwnerAsync();
        await house.EnrolAsync();
        return house;
    }

    // A code works once, so every new proof waits for the next one.
    internal string NextProof(string password = AuthTestHost.Password)
    {
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        return Proof(password, Totp.Code(_secret, Totp.StepAt(_time.GetUtcNow().UtcDateTime)));
    }

    internal async Task<SignInApproveAnswer> AskAsync(string request)
    {
        using var response = await SendAsync(SignInRoutes.Approve, new { request, way = Browser });
        return (await response.Content.ReadFromJsonAsync<SignInApproveAnswer>())!;
    }

    internal Task<HttpResponseMessage> ApproveFreshAsync(string request, string? proof, string? askingOrigin = null) =>
        SendAsync(SignInRoutes.ApproveFresh, Body(request, askingOrigin), proof);

    internal async Task<SignInApproveAnswer> AnswerAsync(string request, string? proof, string? askingOrigin = null)
    {
        using var response = await ApproveFreshAsync(request, proof, askingOrigin);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<SignInApproveAnswer>())!;
    }

    internal async Task<string> ProvenAsync(string request)
    {
        var answer = await AnswerAsync(request, NextProof());
        answer.Status.ShouldBe(SignInApproveStatuses.Done);
        return answer.Release!;
    }

    internal async Task<string?> RefuseAsync(string request, string? askingOrigin = null)
    {
        using var response = await SendAsync(SignInRoutes.Refuse, Body(request, askingOrigin));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<SignInRefuseAnswer>())!.ReturnAddress;
    }

    internal Task<HttpResponseMessage> SendAsync(
        string route, object body, string? proof = null, bool signedIn = true, Action<HttpRequestMessage>? change = null)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, route) { Content = JsonContent.Create(body) };
        message.Headers.Add("Sec-Fetch-Site", "same-origin");
        if (signedIn)
        {
            message.Headers.Add(HeaderNames.Cookie, Cookie);
        }

        if (proof is not null)
        {
            message.Headers.TryAddWithoutValidation(HeaderNames.Authorization, proof);
        }

        change?.Invoke(message);
        return Host.Client.SendAsync(message);
    }

    internal async Task UseAsync(Func<SignInAuthSourceTestDbContext, IServiceProvider, Task> use)
    {
        await using var scope = Host.App.Services.CreateAsyncScope();
        await use(scope.ServiceProvider.GetRequiredService<SignInAuthSourceTestDbContext>(), scope.ServiceProvider);
    }

    internal Task RestrictSessionsAsync() => UseAsync((context, _) =>
        context.Set<OwnerSession>().ExecuteUpdateAsync(set => set.SetProperty(session => session.RecoveryRestricted, true)));

    internal Task SignOutEverywhereAsync() => UseAsync((_, services) =>
        ((KcOwnerSignInSessions<SignInAuthSourceTestDbContext>)services.GetRequiredService<ISignInSourceSessions>())
        .SignOutEverywhereAsync(CancellationToken.None));

    public ValueTask DisposeAsync() => Host.DisposeAsync();

    private static object Body(string request, string? askingOrigin) =>
        askingOrigin is null ? new { request, way = Browser } : new { request, askingOrigin };

    private static string Proof(string password, string? code) =>
        OwnProofTexts.Scheme + " " + Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(
            new { password, code }, new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));

    private async Task EnrolAsync()
    {
        using var started = await SendAsync("/api/session/totp/enrolment", new { }, Proof(AuthTestHost.Password, null));
        started.StatusCode.ShouldBe(HttpStatusCode.OK, await started.Content.ReadAsStringAsync());
        Base32.TryDecode((await started.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("secret").GetString()!, out _secret)
            .ShouldBeTrue();
        using var confirmed = await SendAsync(
            "/api/session/totp", new { code = Totp.Code(_secret, Totp.StepAt(_time.GetUtcNow().UtcDateTime)) });
        confirmed.StatusCode.ShouldBe(HttpStatusCode.OK, await confirmed.Content.ReadAsStringAsync());
    }
}
