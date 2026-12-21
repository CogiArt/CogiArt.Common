// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>What a session route is, handed to the app's callback of <c>MapCogiArtCommonAuth</c> (CSRF filter, extra conventions).</summary>
public enum KcAuthEndpointKind
{
    AnonymousRead = 0,
    AnonymousWrite = 1,
    OwnerRead = 2,
    OwnerWrite = 3,
}