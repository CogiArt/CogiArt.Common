// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>An app that gives every session the same restriction.</summary>
/// <param name="restriction">The answer</param>
internal sealed class FixedAppSessionRestriction(KcSessionRestriction restriction) : IAppSessionRestriction
{
    public ValueTask<KcSessionRestriction> OfAsync(HttpContext http) => ValueTask.FromResult(restriction);
}
