// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Store;

/// <summary>
/// The result of the last check of a connection (test or tool refresh); <see cref="TokenUnreadable"/>: the stored token could not be
/// opened (the app's key ring changed), nothing was sent, the owner must enter the token again. Stored as a small integer: never renumber.
/// </summary>
public enum McpClientConnectionStatus : short
{
    NeverChecked = 0,
    Ok = 1,
    Unauthorized = 2,
    Unreachable = 3,
    AddressRefused = 4,
    Redirected = 5,
    Timeout = 6,
    TooLarge = 7,
    ProtocolError = 8,
    TooManyTools = 9,
    ServerError = 10,
    TokenUnreadable = 11,
}
