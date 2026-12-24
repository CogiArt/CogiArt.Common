// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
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

    /// <summary>The app can hold a restricted session. Without it a restricted session of the source gets no yes, as before.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool AcceptsRestricted { get; init; }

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
