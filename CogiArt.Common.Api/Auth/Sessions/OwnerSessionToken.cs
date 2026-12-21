// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace CogiArt.Common.Api.Auth.Sessions;

/// <summary>
/// A new session id and its hash. The string form prints neither.
/// </summary>
/// <param name="PlainToken">The session id for the cookie</param>
/// <param name="Hash">The lower-case hex SHA-256 of the id, the only form stored</param>
public sealed record OwnerSessionToken(string PlainToken, string Hash)
{
    private bool PrintMembers(StringBuilder builder) => false;
}