// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// Why the last check did not succeed; a fixed category, never an exception text. Every one of them keeps the copy.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<AppLinkProblem>))]
public enum AppLinkProblem
{
    None,
    Unreachable,
    Refused,
    Unreadable,
    ReconnectNeeded,
    ApplyFailed,
}
