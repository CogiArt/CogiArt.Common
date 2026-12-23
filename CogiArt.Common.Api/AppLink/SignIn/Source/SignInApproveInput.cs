// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>The request the source's page passes on to its server.</summary>
public sealed class SignInApproveInput
{
    [Required]
    [StringLength(SignInLimits.MaxRequestLength)]
    public string Request { get; init; } = string.Empty;
}
