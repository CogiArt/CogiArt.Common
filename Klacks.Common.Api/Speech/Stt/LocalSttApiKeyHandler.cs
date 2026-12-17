// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using Klacks.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace Klacks.Common.Api.Speech.Stt;

/// <summary>
/// Adds the key of the speech service as <c>Authorization: Bearer</c> to every request of the speech client (least privilege): a model
/// installation (marked with <see cref="LocalSttContract.InstallRequest"/>) gets only <see cref="KcSpeechOptions.InstallKey"/>, every
/// other request only <see cref="KcSpeechOptions.ApiKey"/>. Without a configured key an ordinary request leaves unchanged; an
/// installation without an installation key is never sent (it is answered 401 here, so the api key is never used for it). The client
/// only ever calls the configured address (redirects are not followed), so a key never goes anywhere else.
/// </summary>
/// <param name="options">The library options with the optional keys of the speech service</param>
public sealed class LocalSttApiKeyHandler(IOptions<KlacksCommonOptions> options) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        AddKey(request) ? base.SendAsync(request, cancellationToken) : Task.FromResult(NotSent(request));

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
        AddKey(request) ? base.Send(request, cancellationToken) : NotSent(request);

    private bool AddKey(HttpRequestMessage request)
    {
        var settings = options.Value.Speech;
        request.Headers.Authorization = null;
        if (request.Options.TryGetValue(LocalSttContract.InstallRequest, out var install) && install)
        {
            if (!settings.HasInstallKey)
            {
                return false;
            }

            request.Headers.Authorization = new AuthenticationHeaderValue(LocalSttContract.BearerScheme, settings.InstallKey!.Trim());
            return true;
        }

        if (settings.HasApiKey)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(LocalSttContract.BearerScheme, settings.ApiKey!.Trim());
        }

        return true;
    }

    private static HttpResponseMessage NotSent(HttpRequestMessage request) =>
        new(HttpStatusCode.Unauthorized) { RequestMessage = request };
}
