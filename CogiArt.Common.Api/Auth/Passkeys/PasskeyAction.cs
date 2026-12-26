// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Auth.Passkeys;

/// <summary>
/// The one request a challenge is made for. Compared exactly, the path in one spelling: a browser writes <c>%3A</c> where the server
/// writes a colon.
/// </summary>
/// <param name="Method">The HTTP method, upper case</param>
/// <param name="Path">The path with its ids and query, as the browser sends it</param>
/// <param name="BodySha256">Base64url of the SHA-256 of the content; null without one</param>
public sealed record PasskeyAction(string Method, string Path, string? BodySha256)
{
    private const char QueryStart = '?';

    /// <param name="method">The HTTP method</param>
    /// <param name="pathAndQuery">The path as a request line carries it, with its query</param>
    /// <param name="bodySha256">The hash of the content</param>
    public static PasskeyAction Of(string method, string pathAndQuery, string? bodySha256)
    {
        var end = pathAndQuery.IndexOf(QueryStart, StringComparison.Ordinal);
        var path = end < 0 ? pathAndQuery : pathAndQuery[..end];
        return new PasskeyAction(
            method, PathString.FromUriComponent(path).ToUriComponent() + (end < 0 ? string.Empty : pathAndQuery[end..]), bodySha256);
    }
}
