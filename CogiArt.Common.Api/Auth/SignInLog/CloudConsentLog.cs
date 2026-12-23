// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Auth.SignInLog;

/// <summary>Writes the owner's agreement to a cloud service to the sign-in log. An app without the auth area has none.</summary>
internal static class CloudConsentLog
{
    internal static async Task RecordAsync(HttpContext http)
    {
        if (!http.RequestServices.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Auth.Enabled)
        {
            return;
        }

        await http.RequestServices.GetRequiredService<SignInEventRecorder>().RecordAsync(
            SignInEventKind.CloudConsentGiven, SignInEventOutcome.Succeeded, null, SignInDeviceReader.Read(http),
            OwnerSessionFeature.Of(http)?.Id);
    }
}
