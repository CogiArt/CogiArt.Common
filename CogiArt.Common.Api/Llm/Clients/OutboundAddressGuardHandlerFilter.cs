// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Outbound;
using Microsoft.Extensions.Http;

namespace CogiArt.Common.Api.Llm.Clients;

/// <summary>
/// Checks every guarded client (<see cref="LlmHttpClientNames.Guarded"/>) after all registrations have built it: with the outbound
/// address guard on, its primary handler must still be the guarded one (<see cref="KcOutboundAddressGuard.IsGuarded"/>). A later
/// <c>ConfigurePrimaryHttpMessageHandler</c> or <c>ConfigureHttpClientDefaults</c> of the app would otherwise replace it silently
/// (the last registration wins); then the client is not built and <see cref="KcOutboundAddressGuardOptions.ReplacedPrimaryHandlerMessage"/>
/// is thrown. With the guard off it checks nothing.
/// </summary>
/// <param name="guard">The outbound address guard</param>
public sealed class OutboundAddressGuardHandlerFilter(KcOutboundAddressGuard guard) : IHttpMessageHandlerBuilderFilter
{
    public Action<HttpMessageHandlerBuilder> Configure(Action<HttpMessageHandlerBuilder> next) => builder =>
    {
        next(builder);
        if (guard.IsOn
            && builder.Name is { } name
            && LlmHttpClientNames.Guarded.Contains(name, StringComparer.Ordinal)
            && !KcOutboundAddressGuard.IsGuarded(builder.PrimaryHandler))
        {
            throw new InvalidOperationException(KcOutboundAddressGuardOptions.ReplacedPrimaryHandlerMessage);
        }
    };
}
