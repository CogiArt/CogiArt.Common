// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.Atrium;

/// <summary>
/// Whether the Atrium installation has a confirmed recovery key; backups can be restored on another computer only with one.
/// </summary>
public enum AtriumRecoveryKeyState
{
    [JsonStringEnumMemberName("missing")]
    Missing,
    [JsonStringEnumMemberName("confirmed")]
    Confirmed,
}
