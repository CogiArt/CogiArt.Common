// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Sections;

namespace CogiArt.Common.Api.Retention;

/// <summary>Offers the days in force to linked apps, never a waiting value. It throws rather than answer with nothing.</summary>
/// <param name="store">The house's setting</param>
internal sealed class ConversationRetentionSectionSource(IOwnerConversationRetentionStore store) : IAppLinkSectionSource
{
    public string Section => AppLinkProtocol.ConversationRetentionSection;

    public async Task<byte[]?> ReadAsync(CancellationToken cancellationToken) =>
        await store.ReadAsync(cancellationToken) is { Days: { } days } view
            ? ConversationRetentionContent.Write(days, view.Chosen)
            : throw new InvalidDataException("The stored conversation retention is not one of the choices.");
}
