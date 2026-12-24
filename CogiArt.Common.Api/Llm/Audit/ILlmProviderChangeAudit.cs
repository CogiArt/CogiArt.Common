// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Llm.Audit;

/// <summary>
/// The app's record of a provider whose endpoint changed (the messages go to another host from now on), for example a security alert.
/// The provider endpoints call it once after a stored write that reported <c>EndpointChanged</c>; the library's default records nothing.
/// Return at once and send anything slow later: other changes of the AI settings may wait for this call.
/// </summary>
public interface ILlmProviderChangeAudit
{
    /// <param name="providerId">The provider whose endpoint changed</param>
    /// <param name="httpContext">The request that changed it (device, address, session for the app's own record)</param>
    Task EndpointChangedAsync(string providerId, HttpContext httpContext, CancellationToken cancellationToken);
}
