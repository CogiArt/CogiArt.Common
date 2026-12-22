// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace CogiArt.Common.Api.AppLink.Wire;

/// <summary>The fixed JSON form inside the sealed messages, independent of the app's JSON options.</summary>
public static class AppLinkJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}
