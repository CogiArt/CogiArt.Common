// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;

namespace CogiArt.Common.Api.Retention;

/// <summary>The linked side's kept value: a local row of its own, which no answer of the source and no disconnect takes away.</summary>
/// <param name="sections">Keeps the local row</param>
internal sealed class SharedSectionKeptConversationRetention(IAppLinkSharedSectionStore sections) : IKeptConversationRetention
{
    private const string Row = AppLinkLocalSections.ConversationRetention;

    public Task<byte[]?> ReadAsync(CancellationToken cancellationToken) => sections.ReadLocalAsync(Row, cancellationToken);

    public Task ChangeAsync(Func<byte[]?, byte[]?> change, CancellationToken cancellationToken) =>
        sections.ChangeLocalAsync(Row, change, cancellationToken);
}
