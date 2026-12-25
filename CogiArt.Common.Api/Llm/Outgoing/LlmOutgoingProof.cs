// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Common.Api.Llm.Outgoing;

/// <summary>
/// Asks for the owner's proof at the house before a change of the AI settings that lets content out anew (<see cref="LlmOutgoingCheck"/>).
/// Where the owner does not sign in at the house the change is made as it is. The house is asked outside the gate, so a slow answer
/// holds up no other change.
/// </summary>
internal static class LlmOutgoingProof
{
    /// <param name="http">The request</param>
    /// <param name="letsOut">Whether the change lets content out anew</param>
    /// <param name="change">Makes the change and answers the request</param>
    internal static async Task<IResult> ChangeAsync(HttpContext http, Func<LlmOutgoingCheck, Task<bool>> letsOut, Func<Task<IResult>> change)
    {
        if (!await KcFreshSignIn.AsksAtHouseAsync(http))
        {
            return await change();
        }

        var services = http.RequestServices;
        var gate = services.GetRequiredService<LlmChoiceGate>();
        var stored = await gate.RunAsync(
            async () => await letsOut(services.GetRequiredService<LlmOutgoingCheck>()) ? null : await change(), http.RequestAborted);
        return stored ?? await KcFreshSignIn.RefusalAsync(http) ?? await gate.RunAsync(change, http.RequestAborted);
    }

    /// <summary>The check alone, for a change that takes long and cannot hold up the others.</summary>
    /// <returns>The refusal, or null when the change may be made</returns>
    internal static async Task<IResult?> RefusalAsync(HttpContext http, Func<LlmOutgoingCheck, Task<bool>> letsOut) =>
        await KcFreshSignIn.AsksAtHouseAsync(http) && await letsOut(http.RequestServices.GetRequiredService<LlmOutgoingCheck>())
            ? await KcFreshSignIn.RefusalAsync(http)
            : null;
}
