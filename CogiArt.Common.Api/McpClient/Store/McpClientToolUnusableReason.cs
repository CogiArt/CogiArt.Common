// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Store;

/// <summary>
/// Why a listed tool can never be offered to a model: its key would not be a valid tool name, its description or its input schema is
/// larger than the area allows. Stored as a small integer: never renumber.
/// </summary>
public enum McpClientToolUnusableReason : short
{
    NameNotUsable = 0,
    DescriptionTooLong = 1,
    SchemaTooLarge = 2,
    ServerUnnamed = 3,
    SchemaInvalid = 4,
}
