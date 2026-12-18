// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Klacks.Common.Api.Hosting;

/// <summary>
/// The Origin rule of the server mode (placeholder until its task).
/// </summary>
/// <param name="next">The next step of the request pipeline</param>
/// <param name="options">The hosting options</param>
public sealed class KcOriginRuleMiddleware(RequestDelegate next, IOptions<KlacksCommonOptions> options)
{
    public Task InvokeAsync(HttpContext context) => next(context);
}
