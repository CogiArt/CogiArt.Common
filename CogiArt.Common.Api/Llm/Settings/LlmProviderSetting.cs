// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.Llm.Settings;

/// <summary>
/// One language-model provider: its id and name, the protected key (never returned), the address and API version, whether it needs a
/// key, whether it is switched on, its rank and whether it is managed at a linked source (<see cref="IsShared"/>; then this app
/// only reads it). <see cref="RowVersion"/> changes with every write of the row, so a write based on an older read is refused.
/// </summary>
public class LlmProviderSetting
{
    public Guid Id { get; set; }

    [MaxLength(LlmFieldLimits.ProviderIdLength)]
    public string ProviderId { get; set; } = string.Empty;

    [MaxLength(LlmFieldLimits.NameLength)]
    public string ProviderName { get; set; } = string.Empty;

    [MaxLength(LlmFieldLimits.SecretLength)]
    public string? ProtectedApiKey { get; set; }

    [MaxLength(LlmFieldLimits.UrlLength)]
    public string? BaseUrl { get; set; }

    [MaxLength(LlmFieldLimits.ApiVersionLength)]
    public string? ApiVersion { get; set; }

    public bool RequiresApiKey { get; set; }

    public bool IsEnabled { get; set; }

    public int Priority { get; set; }

    public bool IsShared { get; set; }

    public uint RowVersion { get; set; }
}