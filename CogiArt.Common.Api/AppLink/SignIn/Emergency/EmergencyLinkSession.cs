// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>
/// The session an app with sessions of its own opens for an emergency link. The library checks both moments again on every request.
/// </summary>
/// <param name="Id">The id the app stores it under</param>
/// <param name="OpenedUtc">When the link was used</param>
/// <param name="EndsUtc">Its fixed end; using the session does not lengthen it</param>
public sealed record EmergencyLinkSession(Guid Id, DateTime OpenedUtc, DateTime EndsUtc);
