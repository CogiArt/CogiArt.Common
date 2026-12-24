// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Sessions;

/// <summary>What the house says about a session it opened, asked at this moment.</summary>
public enum HouseSessionState
{
    Holds = 0,
    Ended = 1,
    Unreachable = 2,
}
