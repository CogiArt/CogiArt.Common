// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>
/// The body of a sign-off: end the one session behind this reference. The source accepts only a reference created for the calling
/// link.
/// </summary>
public sealed class SignInSignOffRequest
{
    public Guid AttemptId { get; init; }

    [Required]
    [StringLength(SignInKinds.MaxLength)]
    public string Kind { get; init; } = string.Empty;

    [Required]
    [StringLength(SignInProtocol.ValueTextLength)]
    public string SessionReference { get; init; } = string.Empty;
}
