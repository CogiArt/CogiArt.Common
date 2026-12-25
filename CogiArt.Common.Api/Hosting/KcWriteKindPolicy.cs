// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Matching;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Applies the kinds of the writing routes when a route is chosen, so it holds for minimal routes, controllers and hubs wherever the app
/// places its routing: a write or WebSocket the kind does not allow gets the answer of <see cref="KcOwnPage"/> in place of the route.
/// Without <see cref="KcHostingOptions.FrameOrigins"/> it takes no part.
/// </summary>
/// <param name="options">The hosting options</param>
internal sealed class KcWriteKindPolicy(IOptions<CogiArtCommonOptions> options) : MatcherPolicy, IEndpointSelectorPolicy
{
    // Anonymous, so that the app's fallback policy does not answer first.
    private static readonly Endpoint Refused = new(
        http => KcOwnPage.Refused(http).ExecuteAsync(http), new EndpointMetadataCollection(new AllowAnonymousAttribute()), "Own page");

    /// <summary>After every other policy, so only candidates that would be chosen are left.</summary>
    public override int Order => int.MaxValue;

    public bool AppliesToEndpoints(IReadOnlyList<Endpoint> endpoints) => options.Value.Hosting.FrameOrigins is { Count: > 0 };

    public Task ApplyAsync(HttpContext httpContext, CandidateSet candidates)
    {
        var write = KcOriginRuleMiddleware.IsWrite(httpContext);
        for (var index = 0; index < candidates.Count; index++)
        {
            if (candidates.IsValidCandidate(index) && !Allows(httpContext.Request, write, candidates[index].Endpoint))
            {
                candidates.ReplaceEndpoint(index, Refused, candidates[index].Values);
            }
        }

        return Task.CompletedTask;
    }

    private bool Allows(HttpRequest request, bool write, Endpoint endpoint)
    {
        var hosting = options.Value.Hosting;
        return KcWriteKinds.Of(endpoint) switch
        {
            KcWriteKind.OwnPage => KcOriginRuleMiddleware.IsFromOwnPage(request, hosting),
            KcWriteKind.Ordinary => true,
            _ when !write => true,
            _ => !request.Headers.Origin.Any(origin => KcAllowedOrigins.IsFrame(origin, hosting)),
        };
    }
}
