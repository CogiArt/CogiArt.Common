// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>
/// The plain content of a sealed answer. Every field is always written, and an unknown, missing or repeated field makes the answer
/// unreadable.
/// </summary>
internal sealed class SignInAnswerContent
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        AllowDuplicateProperties = false,
        NumberHandling = JsonNumberHandling.Strict,
        PropertyNameCaseInsensitive = false,
        RespectNullableAnnotations = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    [JsonRequired]
    public string State { get; init; } = string.Empty;

    [JsonRequired]
    public string? SessionReference { get; init; }

    [JsonRequired]
    public int? RemainingSeconds { get; init; }

    [JsonRequired]
    public int? SecondsSinceSignOutEverywhere { get; init; }
}
