// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Llm.Audit;

/// <summary>
/// The default audit: records nothing.
/// </summary>
public sealed class NoLlmProviderChangeAudit : ILlmProviderChangeAudit
{
    public Task EndpointChangedAsync(string providerId, HttpContext httpContext, CancellationToken cancellationToken) => Task.CompletedTask;
}
