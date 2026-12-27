// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>A new link code, the only time it leaves the server. Not a record, so nothing prints it.</summary>
public sealed class AppLinkCodeCreated
{
    public Guid Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public DateTime ExpiresUtc { get; init; }

    /// <summary>With the own proof on: the rights whoever redeems the code gets; otherwise left out.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Rights { get; init; }

    /// <summary>The app whose details of the owner whoever redeems the code gets; left out without a mark.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AboutMeApp { get; init; }
}
