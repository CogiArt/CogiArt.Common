// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Wire;

/// <summary>What the exchange hands over, only ever sealed with the link key. Not a record, so nothing prints the token.</summary>
public sealed class AppLinkExchangeAnswer
{
    public Guid LinkId { get; init; }

    public string Token { get; init; } = string.Empty;

    public string SourceName { get; init; } = string.Empty;
}
