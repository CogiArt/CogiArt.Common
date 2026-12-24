// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>What the house says about this app's link now.</summary>
public enum AppLinkHouseAnswer
{
    /// <summary>There is no link to ask with.</summary>
    None,

    /// <summary>The link holds and signs the owner in.</summary>
    Holds,

    /// <summary>The house ended the link, does not know it or gives it no sign-in.</summary>
    Ended,

    /// <summary>No usable answer came.</summary>
    Unreachable,
}
