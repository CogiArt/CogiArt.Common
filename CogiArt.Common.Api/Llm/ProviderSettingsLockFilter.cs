// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Llm;

/// <summary>
/// Refuses a provider write with 403 and the problem title <see cref="LlmErrorTexts.ProviderSettingsLockedTitle"/> while
/// <see cref="KcLlmOptions.ProviderSettingsLocked"/> is on. It sits on creating, changing, deleting and discovering providers only, and
/// after the filters of the app's configure callback, so the app's own refusal (no session, no request header) still comes first. The
/// answer carries no fresh-sign-in mark, so a UI never offers a step-up for it.
/// </summary>
/// <param name="options">The library settings with the lock switch</param>
public sealed class ProviderSettingsLockFilter(IOptions<CogiArtCommonOptions> options) : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        if (!options.Value.Llm.ProviderSettingsLocked)
        {
            return next(context);
        }

        return ValueTask.FromResult<object?>(Results.Problem(
            statusCode: StatusCodes.Status403Forbidden, title: LlmErrorTexts.ProviderSettingsLockedTitle));
    }
}
