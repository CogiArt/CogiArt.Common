// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Core;

namespace CogiArt.Common.Api.Retention;

/// <summary>The value as it travels in its section and as a linked app keeps it: the days in force and nothing else.</summary>
/// <param name="Days">The days in force</param>
internal sealed record ConversationRetentionContent(int Days)
{
    internal static byte[] Write(int days) =>
        JsonSerializer.SerializeToUtf8Bytes(new ConversationRetentionContent(days), AppLinkJson.Options);

    /// <returns>Null for anything that is not one of the choices</returns>
    internal static int? Read(byte[] content)
    {
        try
        {
            var read = JsonSerializer.Deserialize<ConversationRetentionContent>(content, AppLinkJson.Options);
            return read is not null && KcConversationRetention.IsChoice(read.Days) ? read.Days : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
