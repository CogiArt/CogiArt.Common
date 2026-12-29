// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.OwnProof;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Llm.Audit;

/// <summary>
/// With the own proof on, the AI changes that need none (a provider switched off or renamed, the default model, most task models) are logged and
/// written to the sign-in log, so the owner can see them. Does nothing otherwise.
/// </summary>
internal static class LlmUnprovenChangeLog
{
    private const string Category = "CogiArt.Common.Api.Llm.UnprovenChange";
    private const string Message = "An AI setting was changed without an own proof: {Route}";

    internal static async Task RecordAsync(HttpContext http)
    {
        var auth = http.RequestServices.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Auth;
        if (!auth.Enabled || !auth.OwnProofPerAction || KcFreshSignIn.IsProven(http))
        {
            return;
        }

        http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(Category)
            .LogInformation(Message, OwnProofRouteKey.Of(http));
        await http.RequestServices.GetRequiredService<SignInEventRecorder>().RecordAsync(
            SignInEventKind.AiSettingChanged, SignInEventOutcome.Succeeded, null, SignInDeviceReader.Read(http),
            OwnerSessionFeature.Of(http)?.Id);
    }
}
