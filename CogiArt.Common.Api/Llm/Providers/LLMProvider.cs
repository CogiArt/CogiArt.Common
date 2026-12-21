// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.Llm.Providers;

public class LLMProvider
{
    private const int ShortTextLength = 50;
    private const int NameLength = 100;
    private const int ApiKeyLength = 2000;
    private const int BaseUrlLength = 200;

    [Required]
    [MaxLength(ShortTextLength)]
    public string ProviderId { get; set; } = string.Empty;

    [Required]
    [MaxLength(NameLength)]
    public string ProviderName { get; set; } = string.Empty;

    [JsonIgnore]
    [MaxLength(ApiKeyLength)]
    public string? ApiKey { get; set; }

    [NotMapped]
    public bool HasApiKey => !string.IsNullOrEmpty(ApiKey); 
    
    public bool IsEnabled { get; set; }

    public bool RequiresApiKey { get; set; } = true;

    [MaxLength(BaseUrlLength)]
    public string? BaseUrl { get; set; } 
    
    [MaxLength(ShortTextLength)]
    public string? ApiVersion { get; set; }
    
    public int Priority { get; set; } 
    
    [Column(TypeName = "jsonb")]
    public Dictionary<string, object>? Settings { get; set; }
}