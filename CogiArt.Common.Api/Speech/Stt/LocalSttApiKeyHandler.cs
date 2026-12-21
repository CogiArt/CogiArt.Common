// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Speech.Stt;

/// <summary>
/// Adds the key of the speech service as <c>Authorization: Bearer</c> to every request of the speech client (least privilege): a model
/// installation (marked with <see cref="LocalSttContract.InstallRequest"/>) gets only <see cref="KcSpeechOptions.InstallKey"/>, every
/// other request only <see cref="KcSpeechOptions.ApiKey"/>. Without a configured key a request goes without any <c>Authorization</c>
/// header; in particular an installation without an installation key is sent keyless (a Klacks.Stt without keys, e.g. on the owner's
/// own computer, installs it; one with keys answers 401/403), never with the api key. The client only ever calls the configured address
/// (redirects are not followed), so a key never goes anywhere else.
/// </summary>
/// <param name="options">The library options with the optional keys of the speech service</param>
public sealed class LocalSttApiKeyHandler(IOptions<CogiArtCommonOptions> options) : DelegatingHandler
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
        request.Headers.Authorization = null;
        var install = request.Options.TryGetValue(LocalSttContract.InstallRequest, out var marked) && marked;
        var key = install
            ? settings.HasInstallKey ? settings.InstallKey : null
            : settings.HasApiKey ? settings.ApiKey : null;
        if (key is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(LocalSttContract.BearerScheme, key.Trim());
        }
    }
}