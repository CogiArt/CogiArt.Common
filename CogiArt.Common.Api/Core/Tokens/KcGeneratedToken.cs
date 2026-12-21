// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace CogiArt.Common.Api.Core.Tokens;

/// <summary>
/// A freshly generated bearer token: the token string (shown once, never stored), its lower-case hex SHA-256 (stored) and its last four
/// characters (shown in a list). The string form shows only the suffix.
/// </summary>
/// <param name="PlainKey">The token string</param>
/// <param name="Hash">Lower-case hex SHA-256 of the UTF-8 token string</param>
/// <param name="DisplaySuffix">The last four characters of the token string</param>
public sealed record KcGeneratedToken(string PlainKey, string Hash, string DisplaySuffix)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(DisplaySuffix)).Append(" = ").Append(DisplaySuffix);
        return true;
    }
}
