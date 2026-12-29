// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Core;

namespace CogiArt.Common.Api.Retention;

/// <summary>The bytes an app that follows a house keeps: the value in force, a waiting one, and the link each came from.</summary>
internal static class ConversationRetentionKeptContent
{
    internal static byte[] Write(ConversationRetentionState state) =>
        JsonSerializer.SerializeToUtf8Bytes(state, AppLinkJson.Options);

    /// <returns>Null when the value in force is not one of the choices; a row that names no link reads as such</returns>
    internal static ConversationRetentionState? Read(byte[] content)
    {
        try
        {
            var read = JsonSerializer.Deserialize<ConversationRetentionState>(content, AppLinkJson.Options);
            return read is not null && KcConversationRetention.IsChoice(read.Days) ? read : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
