// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth;

/// <summary>How far the session of a request is restricted.</summary>
public enum KcSessionRestriction
{
    /// <summary>The app cannot tell; it counts as the strictest restriction, and so does a value that is not named here.</summary>
    Unknown = 0,

    /// <summary>Not restricted, or no session: the route's own authorization decides.</summary>
    None = 1,

    /// <summary>Opened on the recovery way.</summary>
    Recovery = 2,

    /// <summary>Opened with an emergency link.</summary>
    EmergencyLink = 3,
}
