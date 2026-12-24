// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Service;

/// <summary>What a step of the setup did to a connection.</summary>
public enum McpClientSetupOutcome
{
    /// <summary>The connection stands and every tool of the fixed list was accepted, now or before.</summary>
    Ready = 0,

    /// <summary>The app declares no such partner.</summary>
    UnknownApp = 1,

    /// <summary>No connection of the setup has this key.</summary>
    NotPaired = 2,

    /// <summary>The owner made the connection with this key, or changed its token or address; it was left alone.</summary>
    OwnersOwn = 3,

    /// <summary>The address, the secret or its end was refused, or the owner has the maximum of connections; nothing was stored.</summary>
    Refused = 4,

    /// <summary>The connection is stored, but the owner switched it off; the other app was not asked.</summary>
    SwitchedOff = 5,

    /// <summary>The connection is stored, but the other app gave no usable answer; the tools step is still to be done.</summary>
    NotAnswered = 6,

    /// <summary>The other app names itself differently than when its tools were accepted; nothing was accepted.</summary>
    ServerChanged = 7,

    /// <summary>The other app answered, but some tools of the list are missing, changed or unusable and stay off.</summary>
    ToolsOpen = 8,

    /// <summary>The owner's no stands (a deleted connection, an owner reset or a restore); only a new yes connects again.</summary>
    ConsentNeeded = 9,

    /// <summary>The tool is not in the fixed list; only the owner can accept it, in the settings.</summary>
    ToolNotListed = 10,

    /// <summary>The tool is no longer as it was shown, or the fingerprint is wrong; nothing was accepted.</summary>
    ToolNotAsShown = 11,

    /// <summary>The change is accepted, but the owner had switched the tool off, and it stays off.</summary>
    AcceptedOff = 12,
}
