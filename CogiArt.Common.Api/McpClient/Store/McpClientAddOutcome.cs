// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Store;

/// <summary>
/// The result of adding a connection: added, the owner already has the most connections allowed, or the key is taken.
/// </summary>
public enum McpClientAddOutcome
{
    Added = 0,
    TooManyConnections = 1,
    KeyTaken = 2,
}
