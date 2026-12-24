// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Wire;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>
/// The linked side of the protocol spelled out by hand, so the source's routes are tested against the protocol and not against the
/// library's own client.
/// </summary>
internal sealed class LinkedAppProbe
{
    internal const string AppName = "Example Linked";

    private LinkedAppProbe(Guid linkId, string token, byte[] linkKey, string exchangeBody)
    {
        LinkId = linkId;
        Token = token;
        LinkKey = linkKey;
        ExchangeBody = exchangeBody;
    }

    internal Guid LinkId { get; }

    internal string Token { get; }

    internal byte[] LinkKey { get; }

    internal string ExchangeBody { get; }

    internal static (AppLinkExchangeRequest Request, ECDiffieHellman KeyPair) Request(
        AppLinkCode code, byte[]? proofSecret = null, string appName = AppName, string? returnOrigin = null)
    {
        var keyPair = AppLinkCrypto.CreateKeyPair();
        var publicKey = AppLinkCrypto.ExportPublicKey(keyPair);
        var hash = AppLinkCrypto.CodeHash(code.Secret);
        var request = new AppLinkExchangeRequest
        {
            CodeHash = hash,
            AppName = appName,
            ReturnOrigin = returnOrigin,
            PublicKey = Base64Url.EncodeToString(publicKey),
            Proof = Base64Url.EncodeToString(AppLinkCrypto.ExchangeProof(proofSecret ?? code.Secret, hash, appName, publicKey)),
        };
        return (request, keyPair);
    }

    internal static async Task<LinkedAppProbe> ConnectAsync(HttpClient http, string codeText)
    {
        var code = AppLinkCode.Parse(codeText)!;
        var (request, keyPair) = Request(code);
        using (keyPair)
        {
            using var response = await http.PostAsJsonAsync(AppLinkRoutes.Exchange, request);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            return Open(code, keyPair, request, await response.Content.ReadAsStringAsync());
        }
    }

    /// <summary>The app's side of an accepted exchange.</summary>
    internal static LinkedAppProbe Open(AppLinkCode code, ECDiffieHellman keyPair, AppLinkExchangeRequest request, string body)
    {
        var answer = JsonSerializer.Deserialize<AppLinkExchangeResponse>(body, AppLinkJson.Options)!;
        var clientKey = AppLinkCrypto.ExportPublicKey(keyPair);
        var sourceKey = Base64Url.DecodeFromChars(answer.PublicKey);
        var linkKey = AppLinkCrypto.DeriveLinkKey(keyPair, sourceKey, code.Secret, clientKey, sourceKey)!;
        var plain = AppLinkCrypto.Open(
            AppLinkCrypto.ExchangeAnswerKey(linkKey), Sealed(answer.Nonce, answer.Cipher, answer.Tag),
            AppLinkCrypto.ExchangeAnswerData(request.CodeHash, clientKey, sourceKey))!;
        var opened = JsonSerializer.Deserialize<AppLinkExchangeAnswer>(plain, AppLinkJson.Options)!;
        return new LinkedAppProbe(opened.LinkId, opened.Token, linkKey, body);
    }

    internal static HttpRequestMessage FetchRequest(string? token, byte[] requestNumber, string? contentTag = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, AppLinkRoutes.AiProvidersSection);
        request.Headers.Add(AppLinkRoutes.RequestNumberHeader, Base64Url.EncodeToString(requestNumber));
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (contentTag is not null)
        {
            request.Headers.Add(AppLinkRoutes.ContentTagHeader, contentTag);
        }

        return request;
    }

    internal static byte[] NewRequestNumber() => RandomNumberGenerator.GetBytes(AppLinkProtocol.RequestNumberBytes);

    internal async Task<(AppLinkSectionAnswer Answer, string Plain, string Body)> FetchAsync(HttpClient http, string? contentTag = null)
    {
        var number = NewRequestNumber();
        using var response = await http.SendAsync(FetchRequest(Token, number, contentTag));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var body = await response.Content.ReadAsStringAsync();
        var plain = Open(body, number);
        return (JsonSerializer.Deserialize<AppLinkSectionAnswer>(plain, AppLinkJson.Options)!, Encoding.UTF8.GetString(plain), body);
    }

    internal byte[] Open(string body, byte[] requestNumber)
    {
        var message = JsonSerializer.Deserialize<AppLinkSealedResponse>(body, AppLinkJson.Options)!;
        return AppLinkCrypto.Open(
            AppLinkCrypto.SectionKey(LinkKey, requestNumber), Sealed(message.Nonce, message.Cipher, message.Tag),
            AppLinkCrypto.SectionData(LinkId, AppLinkProtocol.AiProvidersSection, requestNumber)).ShouldNotBeNull();
    }

    private static AppLinkSealed Sealed(string nonce, string cipher, string tag) =>
        new(Base64Url.DecodeFromChars(nonce), Base64Url.DecodeFromChars(cipher), Base64Url.DecodeFromChars(tag));
}
