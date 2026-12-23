// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Web;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// The flood limit of start and finish: the same rule as the password sign-in's, counted on its own, so a flood here never locks the
/// owner out of the password.
/// </summary>
public sealed class SignInFloodGate : IDisposable
{
    private readonly KcAuthFloodGate _own = new();

    public ValueTask<object?> FilterAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        _own.FilterAsync(context, next);

    public void Dispose() => _own.Dispose();
}
