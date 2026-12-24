// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Service;

/// <summary>
/// The result of an owner action on a connection: done, unknown (or another owner's), or the field that broke a rule, or the limit.
/// </summary>
public enum McpClientConnectionOutcome
{
    Saved = 0,
    NotFound = 1,
    InvalidKey = 2,
    KeyTaken = 3,
    InvalidName = 4,
    InvalidBaseUrl = 5,
    BaseUrlNotLoopback = 6,
    HostNotAllowed = 7,
    BaseUrlIsSelf = 8,
    InvalidToken = 9,
    TooManyConnections = 10,
    HttpNotOnServer = 11,
    InvalidTokenExpiry = 12,

    /// <summary>The owner's no to this app stands; only for a setup, never for the owner's own routes.</summary>
    ConsentNeeded = 13,
}
