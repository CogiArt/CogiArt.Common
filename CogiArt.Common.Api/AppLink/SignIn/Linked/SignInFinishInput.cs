// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>The body of <see cref="SignInRoutes.Finish"/>.</summary>
public sealed class SignInFinishInput
{
    /// <summary>The empty id when it is missing or not an attempt id at all.</summary>
    [JsonConverter(typeof(SignInAttemptIdConverter))]
    public Guid AttemptId { get; init; }

    [Required]
    [StringLength(SignInProtocol.ValueTextLength)]
    public string Release { get; init; } = string.Empty;
}
