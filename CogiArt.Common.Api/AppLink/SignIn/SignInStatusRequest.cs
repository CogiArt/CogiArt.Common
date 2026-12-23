// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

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

    /// <summary>The app was really used since the last question, which counts at the source as a use of its session.</summary>
    public bool Used { get; init; }
}
