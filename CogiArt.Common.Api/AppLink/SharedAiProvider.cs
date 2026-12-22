// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// A provider as the source hands it over, with its key in plain text; it only ever leaves the process sealed. Deliberately not a
/// record, so no generated string form can print the key.
/// </summary>
public sealed class SharedAiProvider
{
    public string ProviderId { get; init; } = string.Empty;

    public string ProviderName { get; init; } = string.Empty;

    public string? ApiKey { get; init; }

    public string? BaseUrl { get; init; }

    public string? ApiVersion { get; init; }

    public bool RequiresApiKey { get; init; }

    public bool IsEnabled { get; init; }

    public int Priority { get; init; }

    public IReadOnlyList<SharedAiModel> Models { get; init; } = [];

    public override string ToString() => ProviderId;
}
