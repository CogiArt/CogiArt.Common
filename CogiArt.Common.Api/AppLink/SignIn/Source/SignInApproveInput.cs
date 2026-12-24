// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Common.Api.AppLink.Protocol;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>The request the source's page passes on to its server, with exactly one of the two asking sides.</summary>
public sealed class SignInApproveInput
{
    [Required]
    [StringLength(SignInLimits.MaxRequestLength)]
    public string Request { get; init; } = string.Empty;

    /// <summary>"browser" when the request came in the address of the page.</summary>
    [StringLength(SignInLimits.MaxRequestLength)]
    public string? Way { get; init; }

    /// <summary>The origin of the window that asked, as the client shell reports it.</summary>
    [StringLength(AppLinkReturnOrigin.MaxLength)]
    public string? AskingOrigin { get; init; }
}
