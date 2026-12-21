// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// Stands in for the transport in front of the library's steps: registered before <c>AddCogiArtCommon</c>, it runs before them and sets the
/// connection's client address from the test header <see cref="ServerPipelineTests.CallerHeader"/> (no header: no address, like the Unix
/// socket of the proxy).
/// </summary>
internal sealed class TestCallerStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, following) =>
        {
            var caller = context.Request.Headers[ServerPipelineTests.CallerHeader].ToString();
            context.Connection.RemoteIpAddress = caller.Length > 0 ? IPAddress.Parse(caller) : null;
            return following(context);
        });
        next(app);
    };
}
