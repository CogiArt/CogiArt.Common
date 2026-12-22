// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>The state of this app's link: none, waiting for the owner's "use these", active, or revoked by the source.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<AppLinkLinkState>))]
public enum AppLinkLinkState
{
    None,
    Preview,
    Active,
    Revoked,
}
