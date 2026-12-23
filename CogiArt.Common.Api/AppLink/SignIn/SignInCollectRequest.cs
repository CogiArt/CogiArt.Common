// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>
/// The body of a collection, sent by the linked app's server with the link token and a fresh request number in
/// <see cref="AppLinkRoutes.RequestNumberHeader"/>. The source answers alive only when the stored yes has this attempt id and kind
/// and <see cref="SignInCollectionCheck"/> holds, and it hands out a yes once. Not a record, so nothing prints the two secrets.
/// </summary>
public sealed class SignInCollectRequest
{
    public Guid AttemptId { get; init; }

    [Required]
    [StringLength(SignInKinds.MaxLength)]
    public string Kind { get; init; } = string.Empty;

    [Required]
    [StringLength(SignInProtocol.ValueTextLength)]
    public string Verifier { get; init; } = string.Empty;

    [Required]
    [StringLength(SignInProtocol.ValueTextLength)]
    public string ReleaseValue { get; init; } = string.Empty;
}
