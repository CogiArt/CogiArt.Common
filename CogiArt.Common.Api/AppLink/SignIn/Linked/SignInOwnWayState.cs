// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>What an app says about one way of its own door once the owner comes from the house.</summary>
public enum SignInOwnWayState
{
    /// <summary>The app has no such way.</summary>
    Absent = 0,

    /// <summary>A mark of the house does not close it.</summary>
    Open = 1,

    /// <summary>Each mark of the house closes it.</summary>
    Shut = 2,
}
