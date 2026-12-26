// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Common.Api.Auth.Passkeys;

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>The body of <c>POST api/session/passkeys/proof</c>: the one request the owner is about to confirm.</summary>
/// <param name="Method">The HTTP method, upper case</param>
/// <param name="Path">The path with its ids and query, as the browser sends it</param>
/// <param name="BodySha256">Base64url of the SHA-256 of the content; null without one</param>
public sealed record PasskeyActionInput(
    [property: Required, StringLength(PasskeyDefaults.MethodMaxLength), RegularExpression("^[A-Z]+$")] string? Method,
    [property: Required, StringLength(PasskeyDefaults.PathMaxLength), RegularExpression("^/[^\\s]*$")] string? Path,
    [property: RegularExpression("^[A-Za-z0-9_-]{43}$")] string? BodySha256 = null);
