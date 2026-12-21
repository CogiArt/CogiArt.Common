// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>The values of <c>state</c> in the answer of <c>GET api/session</c>.</summary>
public static class SessionStates
{
    public const string SetupRequired = "SetupRequired";
    public const string SignedOut = "SignedOut";
    public const string SignedIn = "SignedIn";
}