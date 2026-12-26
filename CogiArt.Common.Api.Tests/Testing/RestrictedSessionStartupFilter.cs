// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// Gives every request of a test host a session that just signed in, while <see cref="SignedIn"/> is set, or one opened with a
/// recovery code, while <see cref="Restricted"/> is set.
/// </summary>
internal sealed class RestrictedSessionStartupFilter : IStartupFilter
{
    internal bool Restricted { get; set; }

    internal bool SignedIn { get; set; }

    /// <summary>How long ago the session signed in.</summary>
    internal TimeSpan Age { get; set; }

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, following) =>
        {
            if (Restricted || SignedIn)
            {
                context.Features.Set(new OwnerSessionFeature(new ValidatedOwnerSession(Guid.NewGuid(), DateTime.UtcNow - Age, default, Restricted)));
            }

            return following(context);
        });
        next(app);
    };
}
