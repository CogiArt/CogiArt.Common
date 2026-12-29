// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Wire;

namespace CogiArt.Common.Api.Retention;

/// <summary>
/// The linked side: the last valid value is kept in a local row of its own, which no answer of the source and no disconnect takes
/// away. Only a sealed answer with one of the choices changes it.
/// </summary>
/// <param name="links">The link row</param>
/// <param name="sections">Keeps the local row</param>
/// <param name="client">Talks to the source</param>
/// <param name="protector">Opens token and link key</param>
internal sealed class LinkedConversationRetentionOrigin(
    IAppLinkLinkedStore links, IAppLinkSharedSectionStore sections, AppLinkSourceClient client, AppLinkSecretProtector protector)
    : IConversationRetentionOrigin
{
    private const string Row = AppLinkLocalSections.ConversationRetention;

    public async Task<ConversationRetentionState> ReadStoredAsync(CancellationToken cancellationToken)
    {
        if (await sections.ReadLocalAsync(Row, cancellationToken) is not { } kept)
        {
            return ConversationRetentionState.Default;
        }

        return ConversationRetentionContent.Read(kept) is { } read
            ? new ConversationRetentionState(read.Days)
            : throw new InvalidDataException("The kept conversation retention is not one of the choices.");
    }

    public async Task<ConversationRetentionState?> AskAsync(CancellationToken cancellationToken)
    {
        if (await links.ReadAsync(cancellationToken) is not { State: AppLinkLinkState.Preview or AppLinkLinkState.Active } source
            || protector.Unprotect(source.ProtectedToken) is not { } token
            || protector.Unprotect(source.ProtectedLinkKey) is not { } linkKey)
        {
            return null;
        }

        var fetched = await client.FetchSectionAsync(
            source.SourceAddress, Encoding.UTF8.GetString(token), source.LinkId, linkKey, AppLinkProtocol.ConversationRetentionSection,
            contentTag: null, source.ThisMachineOnly, cancellationToken);
        if (fetched.Answer is not { State: AppLinkAnswerStates.Content, Content: { } content }
            || ConversationRetentionContent.Read(content) is not { } read
            || (await links.ReadAsync(cancellationToken))?.LinkId != source.LinkId)
        {
            return null;
        }

        // A value nobody chose, or one of a source whose settings are not taken over yet, may only keep conversations longer.
        var onlyLonger = !read.Chosen || source.State == AppLinkLinkState.Preview;
        return onlyLonger && read.Days < (await ReadStoredAsync(cancellationToken)).Days
            ? null
            : new ConversationRetentionState(read.Days);
    }

    public Task KeepAsync(ConversationRetentionState state, CancellationToken cancellationToken)
    {
        var content = ConversationRetentionContent.Write(state.Days, state.Chosen);
        return sections.ChangeLocalAsync(
            Row, kept => kept is not null && kept.AsSpan().SequenceEqual(content) ? null : content, cancellationToken);
    }
}
