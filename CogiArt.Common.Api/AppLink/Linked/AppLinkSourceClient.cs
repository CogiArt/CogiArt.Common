// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Wire;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// Talks to the source at the one address of the link code. Only an answer that opens with the link key is believed; everything else
/// (unreachable, refused, redirected, damaged) is a problem that changes nothing.
/// </summary>
/// <param name="clients">Creates the named client</param>
public sealed class AppLinkSourceClient(IHttpClientFactory clients)
{
    public async Task<AppLinkExchangeResult> ExchangeAsync(
        AppLinkCode code, string appName, string? returnOrigin, bool thisMachineOnly, CancellationToken cancellationToken)
    {
        using var keyPair = AppLinkCrypto.CreateKeyPair();
        var clientKey = AppLinkCrypto.ExportPublicKey(keyPair);
        var codeHash = AppLinkCrypto.CodeHash(code.Secret);
        using var request = new HttpRequestMessage(HttpMethod.Post, Url(code.Address, AppLinkRoutes.Exchange))
        {
            Content = JsonContent.Create(
                new AppLinkExchangeRequest
                {
                    CodeHash = codeHash,
                    AppName = appName,
                    ReturnOrigin = returnOrigin,
                    PublicKey = Base64Url.EncodeToString(clientKey),
                    Proof = Base64Url.EncodeToString(AppLinkCrypto.ExchangeProof(code.Secret, codeHash, appName, clientKey)),
                },
                options: AppLinkJson.Options),
        };
        request.Options.Set(AppLinkRequestOptions.ThisMachineOnly, thisMachineOnly);
        var differs = false;
        var (body, problem) = await SendAsync(request, cancellationToken, status => differs = status == HttpStatusCode.Conflict);
        if (body is null)
        {
            return new AppLinkExchangeResult(null, problem, differs);
        }

        try
        {
            var response = JsonSerializer.Deserialize<AppLinkExchangeResponse>(body, AppLinkJson.Options)!;
            var sourceKey = Base64Url.DecodeFromChars(response.PublicKey);
            var linkKey = AppLinkCrypto.DeriveLinkKey(keyPair, sourceKey, code.Secret, clientKey, sourceKey);
            var plain = linkKey is null
                ? null
                : AppLinkCrypto.Open(
                    AppLinkCrypto.ExchangeAnswerKey(linkKey), Sealed(response.Nonce, response.Cipher, response.Tag),
                    AppLinkCrypto.ExchangeAnswerData(codeHash, clientKey, sourceKey));
            var answer = plain is null ? null : JsonSerializer.Deserialize<AppLinkExchangeAnswer>(plain, AppLinkJson.Options);
            return answer is null || string.IsNullOrEmpty(answer.Token)
                ? new AppLinkExchangeResult(null, AppLinkProblem.Unreadable)
                : new AppLinkExchangeResult(
                    new AppLinkGrant { LinkId = answer.LinkId, Token = answer.Token, LinkKey = linkKey!, SourceName = answer.SourceName },
                    AppLinkProblem.None);
        }
        catch (Exception exception) when (IsDamaged(exception))
        {
            return new AppLinkExchangeResult(null, AppLinkProblem.Unreadable);
        }
    }

    /// <param name="address">The source's address</param>
    /// <param name="token">The link token</param>
    /// <param name="linkId">The link</param>
    /// <param name="linkKey">The link key</param>
    /// <param name="contentTag">The tag of the content held, so an unchanged source sends none</param>
    /// <param name="sameMachineId">The file written for this fetch, when the source may run on this computer</param>
    /// <param name="thisMachineOnly">The link is one root attested: the token never leaves this machine</param>
    /// <param name="cancellationToken">Cancels</param>
    public async Task<AppLinkFetchResult> FetchAsync(
        string address, string token, Guid linkId, byte[] linkKey, string? contentTag, string? sameMachineId,
        bool thisMachineOnly, CancellationToken cancellationToken)
    {
        var requestNumber = RandomNumberGenerator.GetBytes(AppLinkProtocol.RequestNumberBytes);
        using var request = SectionRequest(address, AppLinkRoutes.AiProvidersSection, token, requestNumber, contentTag, thisMachineOnly);
        if (sameMachineId is not null)
        {
            request.Headers.Add(AppLinkRoutes.SameMachineHeader, sameMachineId);
        }

        var (body, problem) = await SendAsync(request, cancellationToken);
        if (body is null)
        {
            return new AppLinkFetchResult(null, problem);
        }

        try
        {
            var answer = Open<AppLinkSectionAnswer>(body, linkId, linkKey, AppLinkProtocol.AiProvidersSection, requestNumber);
            return answer is null || !IsComplete(answer, contentTag)
                ? new AppLinkFetchResult(null, AppLinkProblem.Unreadable)
                : new AppLinkFetchResult(answer, AppLinkProblem.None);
        }
        catch (Exception exception) when (IsDamaged(exception))
        {
            return new AppLinkFetchResult(null, AppLinkProblem.Unreadable);
        }
    }

    /// <param name="address">The source's address</param>
    /// <param name="token">The link token</param>
    /// <param name="linkId">The link</param>
    /// <param name="linkKey">The link key</param>
    /// <param name="section">The section of shared settings</param>
    /// <param name="contentTag">The tag of the content held, so an unchanged source sends none</param>
    /// <param name="thisMachineOnly">The link is one root attested: the token never leaves this machine</param>
    /// <param name="cancellationToken">Cancels</param>
    public Task<AppLinkSectionFetchResult> FetchSectionAsync(
        string address, string token, Guid linkId, byte[] linkKey, string section, string? contentTag,
        bool thisMachineOnly, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(section, AboutMeMaskSection.Name);
        return FetchAnySectionAsync(address, token, linkId, linkKey, section, contentTag, thisMachineOnly, cancellationToken);
    }

    /// <summary>The same also for the values for replacing, which only the masking asks for.</summary>
    internal async Task<AppLinkSectionFetchResult> FetchAnySectionAsync(
        string address, string token, Guid linkId, byte[] linkKey, string section, string? contentTag,
        bool thisMachineOnly, CancellationToken cancellationToken)
    {
        var requestNumber = RandomNumberGenerator.GetBytes(AppLinkProtocol.RequestNumberBytes);
        using var request = SectionRequest(address, AppLinkRoutes.SectionOf(section), token, requestNumber, contentTag, thisMachineOnly);
        HttpStatusCode? refusal = null;
        var (body, problem) = await SendAsync(
            request, cancellationToken,
            status => refusal = status);
        if (body is null)
        {
            return new AppLinkSectionFetchResult(
                null, Unreachable: problem == AppLinkProblem.Unreachable, NotKnown: refusal == HttpStatusCode.NotFound,
                LinkRefused: refusal is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden);
        }

        try
        {
            return new AppLinkSectionFetchResult(Open<AppLinkSharedAnswer>(body, linkId, linkKey, section, requestNumber));
        }
        catch (Exception exception) when (IsDamaged(exception))
        {
            return new AppLinkSectionFetchResult(null);
        }
    }

    /// <summary>Tells the source that this app leaves, within a short time.</summary>
    /// <param name="address">The source's address</param>
    /// <param name="token">The link token, which names the only link the source ends</param>
    /// <param name="thisMachineOnly">The link is one root attested: the token never leaves this machine</param>
    /// <returns>False when the source did not confirm it (unreachable, refused, too old to know the route)</returns>
    public async Task<bool> SignOffAsync(string address, string token, bool thisMachineOnly)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(AppLinkLimits.SignOffTimeoutSeconds));
        using var request = new HttpRequestMessage(HttpMethod.Delete, Url(address, AppLinkRoutes.Link));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Options.Set(AppLinkRequestOptions.ThisMachineOnly, thisMachineOnly);
        try
        {
            using var client = clients.CreateClient(AppLinkHttpClientNames.Source);
            using var response = await client.SendAsync(request, limit.Token);
            return response.StatusCode == HttpStatusCode.NoContent;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or OperationCanceledException)
        {
            return false;
        }
    }

    private static HttpRequestMessage SectionRequest(
        string address, string route, string token, byte[] requestNumber, string? contentTag, bool thisMachineOnly)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, Url(address, route));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add(AppLinkRoutes.RequestNumberHeader, Base64Url.EncodeToString(requestNumber));
        request.Options.Set(AppLinkRequestOptions.ThisMachineOnly, thisMachineOnly);
        if (contentTag is not null)
        {
            request.Headers.Add(AppLinkRoutes.ContentTagHeader, contentTag);
        }

        return request;
    }

    private static TAnswer? Open<TAnswer>(byte[] body, Guid linkId, byte[] linkKey, string section, byte[] requestNumber)
        where TAnswer : class
    {
        var response = JsonSerializer.Deserialize<AppLinkSealedResponse>(body, AppLinkJson.Options)!;
        var plain = response.Version != AppLinkProtocol.Version
            ? null
            : AppLinkCrypto.Open(
                AppLinkCrypto.SectionKey(linkKey, requestNumber), Sealed(response.Nonce, response.Cipher, response.Tag),
                AppLinkCrypto.SectionData(linkId, section, requestNumber));
        return plain is null ? null : JsonSerializer.Deserialize<TAnswer>(plain, AppLinkJson.Options);
    }

    private async Task<(byte[]? Body, AppLinkProblem Problem)> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken, Action<HttpStatusCode>? refused = null)
    {
        try
        {
            using var client = clients.CreateClient(AppLinkHttpClientNames.Source);
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                refused?.Invoke(response.StatusCode);
            }

            return response.IsSuccessStatusCode
                ? (await response.Content.ReadAsByteArrayAsync(cancellationToken), AppLinkProblem.None)
                : (null, AppLinkProblem.Refused);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return (null, AppLinkProblem.Unreachable);
        }
    }

    private static bool IsComplete(AppLinkSectionAnswer answer, string? heldTag) =>
        answer.State switch
        {
            AppLinkAnswerStates.Revoked => true,
            AppLinkAnswerStates.Unchanged => heldTag is not null && string.Equals(answer.ContentTag, heldTag, StringComparison.Ordinal),
            AppLinkAnswerStates.Content => answer is { ContentTag: not null, Content.Providers: not null }
                && answer.Content.Providers.All(provider => provider is { ProviderId: not null, Models: not null }
                    && provider.Models.All(model => model is { ModelId: not null, ApiModelId: not null })),
            _ => false,
        };

    private static bool IsDamaged(Exception exception) =>
        exception is JsonException or FormatException or NullReferenceException or ArgumentException;

    private static AppLinkSealed Sealed(string nonce, string cipher, string tag) =>
        new(Base64Url.DecodeFromChars(nonce), Base64Url.DecodeFromChars(cipher), Base64Url.DecodeFromChars(tag));

    private static Uri Url(string address, string route) => new(new Uri(address), route);
}
