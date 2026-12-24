// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using CogiArt.Common.Api.AppLink.Protocol;

namespace CogiArt.Common.Api.AppLink.Wire;

/// <summary>The linked app's side of the exchange. The code secret itself is never part of it.</summary>
public sealed class AppLinkExchangeRequest
{
    [Required]
    [StringLength(AppLinkLimits.HashLength, MinimumLength = AppLinkLimits.HashLength)]
    public string CodeHash { get; init; } = string.Empty;

    [Required]
    [StringLength(AppLinkLimits.NameLength)]
    public string AppName { get; init; } = string.Empty;

    /// <summary>Where the app has the browser come back to; a code of root's pairing works for that origin only.</summary>
    [StringLength(AppLinkReturnOrigin.MaxLength)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ReturnOrigin { get; init; }

    [Required]
    [StringLength(AppLinkLimits.MaxExchangeFieldLength)]
    public string PublicKey { get; init; } = string.Empty;

    [Required]
    [StringLength(AppLinkLimits.MaxExchangeFieldLength)]
    public string Proof { get; init; } = string.Empty;
}
