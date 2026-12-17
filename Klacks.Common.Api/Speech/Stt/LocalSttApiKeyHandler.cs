// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using Klacks.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace Klacks.Common.Api.Speech.Stt;

/// <summary>
/// Adds the configured key of the speech service as <c>Authorization: Bearer</c> to every request of the speech client; without a
/// configured key the request leaves unchanged. The client only ever calls the configured address (redirects are not followed), so the
/// key never goes anywhere else.
/// </summary>
/// <param name="options">The library options with the optional key of the speech service</param>
public sealed class LocalSttApiKeyHandler(IOptions<KlacksCommonOptions> options) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        AddKey(request);
        return base.SendAsync(request, cancellationToken);
    }

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        AddKey(request);
        return base.Send(request, cancellationToken);
    }

    private void AddKey(HttpRequestMessage request)
    {
        var settings = options.Value.Speech;
        if (settings.HasApiKey)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(LocalSttContract.BearerScheme, settings.ApiKey!.Trim());
        }
    }
}
