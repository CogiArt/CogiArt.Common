// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>The state of a connected app at the source.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<AppLinkClientState>))]
public enum AppLinkClientState
{
    Waiting,
    Active,
    Revoked,
}
