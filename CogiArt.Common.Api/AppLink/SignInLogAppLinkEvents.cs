// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Web;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// The default alarm of a source with the library's Auth area: a connecting app is written to the sign-in log, with the address and
/// device of the request. The name the app gave is not proven and is not written.
/// </summary>
/// <param name="recorder">Writes the sign-in log</param>
public sealed class SignInLogAppLinkEvents(SignInEventRecorder recorder) : IAppLinkEvents
{
    public Task ConnectedAsync(Guid linkId, string appName, HttpContext context, CancellationToken cancellationToken) =>
        recorder.RecordAsync(
            SignInEventKind.AppConnected, SignInEventOutcome.Succeeded, method: null, SignInDeviceReader.Read(context), sessionId: null);
}
