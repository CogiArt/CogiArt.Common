// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;
using System.Buffers.Text;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Tokens;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>One connected app as the source stored it, and the calls its server makes to the three link routes.</summary>
internal sealed class SignInTestLink
{
    private const int FirstReturnPort = 20000;
    private static int _lastReturnPort = FirstReturnPort;

    private SignInTestLink(HttpClient client, Guid id, string token, byte[] key, string? returnOrigin)
    {
        Client = client;
        Id = id;
        Token = token;
        Key = key;
        ReturnOrigin = returnOrigin;
    }

    private HttpClient Client { get; }

    internal Guid Id { get; }

    internal string Token { get; }

    internal byte[] Key { get; }

    /// <summary>What the source stored; every test link has one of its own, as every connected app has.</summary>
    internal string? ReturnOrigin { get; }

    internal static async Task<SignInTestLink> CreateAsync(
        WebApplication source, string allowedSections = "ai-providers,sign-in", AppLinkClientState state = AppLinkClientState.Active,
        bool withReturnOrigin = true)
    {
        await using var scope = source.Services.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        var token = KcTokenGenerator.Generate(options.AppLink.TokenPrefix);
        var key = RandomNumberGenerator.GetBytes(SignInProtocol.ValueBytes);
        var id = Guid.NewGuid();
        var returnOrigin = withReturnOrigin ? $"http://127.0.0.1:{Interlocked.Increment(ref _lastReturnPort)}" : null;
        var context = scope.ServiceProvider.GetRequiredService<SignInSourceTestDbContextAccessor>().Context;
        context.Add(new AppLinkClient
        {
            Id = id,
            Label = "Linked app",
            State = state,
            TokenHash = token.Hash,
            ProtectedLinkKey = scope.ServiceProvider.GetRequiredService<AppLinkSecretProtector>().Protect(key),
            AllowedSections = allowedSections,
            ReturnOrigin = returnOrigin,
            CreatedUtc = DateTime.UtcNow,
        });
        await context.SaveChangesAsync();
        return new SignInTestLink(source.GetTestClient(), id, token.PlainKey, key, returnOrigin);
    }

    internal static byte[] Number() => RandomNumberGenerator.GetBytes(AppLinkProtocol.RequestNumberBytes);

    internal async Task<HttpResponseMessage> PostAsync(string route, object body, byte[] number, string? token = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, route) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token ?? Token);
        request.Headers.Add(AppLinkRoutes.RequestNumberHeader, Base64Url.EncodeToString(number));
        return await Client.SendAsync(request);
    }

    internal async Task<SignInResult> CollectAsync(Guid attempt, SignInVerifier verifier, string release, bool acceptsRestricted = false,
        SignInKind kind = SignInKind.Open)
    {
        var number = Number();
        var body = new SignInCollectRequest
        {
            AttemptId = attempt, Kind = SignInKinds.Text(kind), Verifier = verifier.Format(), ReleaseValue = release, AcceptsRestricted = acceptsRestricted,
        };
        var response = await PostAsync(SignInRoutes.Collect, body, number);
        return await ReadAsync(response, SignInAnswerPurpose.Approval, attempt, null, number, kind);
    }

    internal async Task<SignInResult> StatusAsync(
        Guid attempt, string? reference = null, bool used = false, SignInKind kind = SignInKind.Open, string? verifierHash = null,
        bool wantsCredentialVersion = false)
    {
        var number = Number();
        var body = new SignInStatusRequest
        {
            AttemptId = attempt, Kind = SignInKinds.Text(kind), SessionReference = reference, Used = used, VerifierHash = verifierHash,
            WantsCredentialVersion = wantsCredentialVersion,
        };
        var response = await PostAsync(SignInRoutes.Status, body, number);
        return await ReadAsync(response, SignInAnswerPurpose.Status, attempt, reference, number, kind);
    }

    internal async Task<SignInResult> SignOffAsync(Guid attempt, string reference, SignInKind kind = SignInKind.Open)
    {
        var number = Number();
        var body = new SignInSignOffRequest
        {
            AttemptId = attempt, Kind = SignInKinds.Text(kind), SessionReference = reference,
        };
        var response = await PostAsync(SignInRoutes.SignOff, body, number);
        return await ReadAsync(response, SignInAnswerPurpose.SignOff, attempt, reference, number, kind);
    }

    internal async Task<SignInResult> ReadAsync(
        HttpResponseMessage response, SignInAnswerPurpose purpose, Guid attempt, string? reference, byte[] number,
        SignInKind kind = SignInKind.Open)
    {
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
        var context = new SignInAnswerContext(Id, kind, attempt, reference, number);
        return SignInAnswers.Read(purpose, Key, context, await response.Content.ReadAsByteArrayAsync());
    }
}
