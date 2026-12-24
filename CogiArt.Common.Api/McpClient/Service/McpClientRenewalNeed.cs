// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Service;

/// <summary>Whether the secret of a connection the setup made is to be renewed now.</summary>
public enum McpClientRenewalNeed
{
    /// <summary>It ends soon, its end is unknown, or the other app refuses it.</summary>
    Due = 0,

    NotDue = 1,

    /// <summary>An earlier renewal is undecided and the other app cannot be asked; another one now would only get in its way.</summary>
    Undecided = 2,

    /// <summary>The app declares no such partner.</summary>
    UnknownApp = 3,

    NotPaired = 4,

    /// <summary>The owner made the connection or changed its token or address; it is never renewed.</summary>
    OwnersOwn = 5,

    /// <summary>The owner switched the connection off; it is not renewed.</summary>
    SwitchedOff = 6,

    /// <summary>It ends soon, but the other app does not answer; a secret nobody can confirm now would only lapse.</summary>
    NotAnswering = 7,
}
