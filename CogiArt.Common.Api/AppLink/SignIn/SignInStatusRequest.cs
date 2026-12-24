// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>
/// The body of a status question. For a session that did not come from the source the attempt id is a fresh random one, the kind
/// open and the session reference null; the answer then tells only whether the link holds and when the owner signed out everywhere.
/// </summary>
public sealed class SignInStatusRequest
{
    public Guid AttemptId { get; init; }

    [Required]
    [StringLength(SignInKinds.MaxLength)]
    public string Kind { get; init; } = string.Empty;

    [StringLength(SignInProtocol.ValueTextLength)]
    public string? SessionReference { get; init; }

    /// <summary>
    /// Only with the kind fresh and without a session reference: announces this attempt, so that the source asks its owner for a proof
    /// only when the app's own server asked for it. The lower-case hex hash the request carries too.
    /// </summary>
    [StringLength(SignInRandomValue.HashLength)]
    public string? VerifierHash { get; init; }

    /// <summary>The app was really used since the last question, which counts at the source as a use of its session.</summary>
    public bool Used { get; init; }

    /// <summary>
    /// The app wants <see cref="SignInResult.CredentialVersion"/> in the answer. Only on this wish, because an older app refuses an
    /// answer with a member it does not know; an older source ignores the wish.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool WantsCredentialVersion { get; set; }
}
