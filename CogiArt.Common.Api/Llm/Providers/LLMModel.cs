// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CogiArt.Common.Api.Llm.Providers;

public class LLMModel
{
    private const int ShortTextLength = 50;
    private const int NameLength = 100;
    private const int DescriptionLength = 500;

    [Required]
    [MaxLength(ShortTextLength)]
    public string ModelId { get; set; } = string.Empty;
    
    [Required]
    [MaxLength(NameLength)]
    public string ModelName { get; set; } = string.Empty;
    
    [Required]
    [MaxLength(ShortTextLength)]
    public string ApiModelId { get; set; } = string.Empty;
    
    [Required]
    [MaxLength(ShortTextLength)]
    public string ProviderId { get; set; } = string.Empty;
    
    public bool IsEnabled { get; set; }
    
    public bool IsDefault { get; set; }
    
    [Column(TypeName = "decimal(10, 6)")]
    public decimal CostPerInputToken { get; set; } // Cost per 1000 tokens
    
    [Column(TypeName = "decimal(10, 6)")]
    public decimal CostPerOutputToken { get; set; } // Cost per 1000 tokens

    /// <summary>
    /// Cost per 1000 prompt tokens written into the provider's prompt cache. Null means the provider
    /// falls back to its documented multiple of <see cref="CostPerInputToken"/>, which also depends on
    /// the requested cache TTL — set this explicitly once a model's rate is known.
    /// </summary>
    [Column(TypeName = "decimal(10, 6)")]
    public decimal? CostPerCacheWriteToken { get; set; }

    /// <summary>
    /// Cost per 1000 prompt tokens served from the provider's prompt cache. Null means the provider
    /// falls back to its documented multiple of <see cref="CostPerInputToken"/>.
    /// </summary>
    [Column(TypeName = "decimal(10, 6)")]
    public decimal? CostPerCacheReadToken { get; set; }


    /// <summary>
    /// Operator-maintained JSON map of request parameters this model deviates on, e.g. {"temperature": false}.
    /// A parameter listed here overrides the built-in default rule; anything not listed stays undecided.
    /// Exists because Klacks cannot know which provider or model a customer runs, so a newly discovered
    /// incompatibility must be fixable in the settings instead of requiring a release.
    /// </summary>
    public string? SupportedParameters { get; set; }

    public int MaxTokens { get; set; } = LLMModelDefaults.DefaultModelMaxTokens;
    
    public int ContextWindow { get; set; } = LLMModelDefaults.DefaultContextWindow;
    
    [MaxLength(DescriptionLength)]
    public string? Description { get; set; }
    
    [MaxLength(ShortTextLength)]
    public string? Category { get; set; }
    
    public DateTime? ReleasedAt { get; set; }
    
    public DateTime? DeprecatedAt { get; set; }
}