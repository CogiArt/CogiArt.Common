// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp;

/// <summary>
/// Another app the setup may issue a token for (<see cref="KcMcpOptions.AppPartners"/>). What it may do is fixed here in the program; no
/// command and no route can widen it.
/// </summary>
/// <param name="App">The app's short key: a lower-case letter, then up to 11 letters or digits</param>
/// <param name="Label">The name of its token in the owner's list</param>
/// <param name="Scope">The one scope its token gets; null only when the app declares no scopes. Never one that needs a confirmation</param>
/// <param name="OwnerId">The owner the token belongs to; null takes the app's <c>ICurrentOwnerId</c>, which then has to answer without a
/// request</param>
public sealed record KcMcpAppPartner(string App, string Label, string? Scope, int? OwnerId = null);
