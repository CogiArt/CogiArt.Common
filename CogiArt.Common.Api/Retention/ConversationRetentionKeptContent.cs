// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Core;

namespace CogiArt.Common.Api.Retention;

/// <summary>What a following app keeps; a row with the days only reads as one with no link.</summary>
/// <param name="Days">The last valid value</param>
/// <param name="LinkId">The link that answered last with a value while taken over</param>
/// <param name="LinkedUtc">When it answered so first</param>
internal sealed record ConversationRetentionKeptContent(int Days, Guid? LinkId = null, DateTime? LinkedUtc = null)
{
    internal byte[] Write() => JsonSerializer.SerializeToUtf8Bytes(this, AppLinkJson.Options);

    /// <returns>Null when the value is none of the choices</returns>
    internal static ConversationRetentionKeptContent? Read(byte[] content)
    {
        try
        {
            var read = JsonSerializer.Deserialize<ConversationRetentionKeptContent>(content, AppLinkJson.Options);
            return read is not null && KcConversationRetention.IsChoice(read.Days) ? read : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
