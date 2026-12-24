// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Protocol;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// Calls the source's sign-in routes with the link token and opens the sealed answers. It never throws: what cannot be asked is
/// "unreachable", what cannot be read is "unreadable".
/// </summary>
/// <param name="clients">The one client that talks to the source</param>
/// <param name="time">Bounds each call</param>
public sealed class SignInSourceClient(IHttpClientFactory clients, TimeProvider time)
{
    public Task<SignInCallResult> CollectAsync(SignInActiveLink link, SignInCollectRequest body, SignInKind kind) =>
        SendAsync(link, SignInRoutes.Collect, body, SignInAnswerPurpose.Approval, kind, body.AttemptId, null);

    public Task<SignInCallResult> StatusAsync(SignInActiveLink link, SignInStatusRequest body, SignInKind kind) =>
        SendAsync(link, SignInRoutes.Status, body, SignInAnswerPurpose.Status, kind, body.AttemptId, body.SessionReference);

    public Task<SignInCallResult> SignOffAsync(SignInActiveLink link, SignInSignOffRequest body, SignInKind kind) =>
        SendAsync(link, SignInRoutes.SignOff, body, SignInAnswerPurpose.SignOff, kind, body.AttemptId, body.SessionReference);

    private async Task<SignInCallResult> SendAsync<TBody>(
        SignInActiveLink link, string route, TBody body, SignInAnswerPurpose purpose, SignInKind kind, Guid attemptId, string? reference)
    {
        var number = RandomNumberGenerator.GetBytes(AppLinkProtocol.RequestNumberBytes);
        using var timeout = new CancellationTokenSource(SignInLimits.CallTimeout, time);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(link.Address), route))
            {
                Content = JsonContent.Create(body),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", link.Token);
            // A sign-in is asked of this machine only, in every mode.
            request.Options.Set(AppLinkRequestOptions.ThisMachineOnly, true);
            request.Headers.Add(AppLinkRoutes.RequestNumberHeader, Base64Url.EncodeToString(number));
            using var client = clients.CreateClient(AppLinkHttpClientNames.Source);
            using var response = await client.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                return new SignInCallResult(
                    SignInResult.FromFailedCall(response.StatusCode), response.StatusCode == HttpStatusCode.Unauthorized);
            }

            var context = new SignInAnswerContext(link.LinkId, kind, attemptId, reference, number);
            var bytes = await response.Content.ReadAsByteArrayAsync(timeout.Token);
            return new SignInCallResult(SignInAnswers.Read(purpose, link.Key, context, bytes), false);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or OperationCanceledException)
        {
            return new SignInCallResult(SignInResult.Unreachable, false);
        }
    }
}
