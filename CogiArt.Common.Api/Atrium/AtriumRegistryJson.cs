// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.Atrium;

/// <summary>
/// The JSON options used to read the registry: camelCase names and string enums as Atrium writes them; unknown fields are ignored.
/// </summary>
public static class AtriumRegistryJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}
