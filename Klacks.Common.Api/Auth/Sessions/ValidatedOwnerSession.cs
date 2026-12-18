// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Auth.Sessions;

/// <summary>
/// The session a request was validated against.
/// </summary>
/// <param name="Id">The row id of the session</param>
/// <param name="AuthenticatedUtc">The last real sign-in or step-up, the base of the freshness rule</param>
/// <param name="AuthMethod">How the session was opened</param>
public sealed record ValidatedOwnerSession(Guid Id, DateTime AuthenticatedUtc, OwnerAuthMethod AuthMethod);