// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Service;

/// <summary>
/// What became of a renewed secret at the receiving connection.
/// </summary>
public enum McpClientTokenRenewalOutcome
{
    /// <summary>The other app took the renewed secret; the old one is gone.</summary>
    Renewed = 0,

    /// <summary>The other app could not be asked. Both secrets are kept, the next run decides.</summary>
    Unconfirmed = 1,

    /// <summary>The other app refused the renewed secret; the old one is in use again.</summary>
    FellBack = 2,

    /// <summary>An earlier renewal is still undecided and the other app cannot be asked; nothing was stored.</summary>
    EarlierUndecided = 3,

    NotFound = 4,

    /// <summary>The connection was not made by the setup, or belongs to another token.</summary>
    OtherToken = 5,

    /// <summary>The owner switched the connection off.</summary>
    SwitchedOff = 6,

    InvalidSecret = 7,

    /// <summary>The owner changed the connection meanwhile; the change stands.</summary>
    ChangedMeanwhile = 8,
}
