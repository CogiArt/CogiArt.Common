// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Llm.Outgoing;

/// <summary>
/// Asks for the owner's proof before a change of the AI settings that lets content out anew (<see cref="LlmOutgoingCheck"/>): at the
/// house for the default model and every task, with the Auth area for the tasks that correct dictated texts.
/// Elsewhere the change is made as it is. The house is asked outside the gate, so a slow answer
/// holds up no other change.
/// </summary>
internal static class LlmOutgoingProof
{
    /// <param name="http">The request</param>
    /// <param name="letsOut">Whether the change lets content out anew</param>
    /// <param name="change">Makes the change and answers the request</param>
    internal static async Task<IResult> ChangeAsync(HttpContext http, Func<LlmOutgoingCheck, Task<bool>> letsOut, Func<Task<IResult>> change)
    {
        if (await CheckAsync(http) is not { } check)
        {
            return await change();
        }

        var gate = http.RequestServices.GetRequiredService<LlmChoiceGate>();
        var stored = await gate.RunAsync(
            async () => await letsOut(check) ? null : await change(), http.RequestAborted);
        return stored ?? await KcFreshSignIn.RefusalAsync(http) ?? await gate.RunAsync(change, http.RequestAborted);
    }

    /// <summary>The check alone, for a change that takes long and cannot hold up the others.</summary>
    /// <returns>The refusal, or null when the change may be made</returns>
    internal static async Task<IResult?> RefusalAsync(HttpContext http, Func<LlmOutgoingCheck, Task<bool>> letsOut) =>
        await CheckAsync(http) is { } check && await letsOut(check)
            ? await KcFreshSignIn.RefusalAsync(http)
            : null;

    /// <returns>Null when no change of this request needs a proof</returns>
    private static async Task<LlmOutgoingCheck?> CheckAsync(HttpContext http)
    {
        // Where every action takes its own proof, each such change does.
        var everything = http.RequestServices.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Auth is { Enabled: true, OwnProofPerAction: true }
            || await KcFreshSignIn.AsksAtHouseAsync(http);
        return everything || await KcFreshSignIn.AsksAsync(http)
            ? new LlmOutgoingCheck(
                http.RequestServices.GetRequiredService<LlmEffectiveModelsReader>(),
                http.RequestServices.GetRequiredService<LlmTaskRegistry>(),
                speechOnly: !everything)
            : null;
    }
}
