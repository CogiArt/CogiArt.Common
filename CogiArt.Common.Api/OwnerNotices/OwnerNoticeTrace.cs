// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Core.Notices;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.OwnerNotices;

/// <summary>
/// The sign-in log row of a notice that was closed, for an event that wrote none where it happened. A kind this list does not
/// know gets a row, so a new kind is never left out by forgetting it here.
/// </summary>
internal static class OwnerNoticeTrace
{
    private const int MaxDays = 999;

    /// <param name="context">The context that closed the notices, with its transaction open; without the sign-in log nothing is written</param>
    /// <param name="closed">The notices that were just closed</param>
    /// <param name="appSessions">The app has sessions of its own, whose emergency links write no row</param>
    internal static async Task WriteAsync(DbContext context, IReadOnlyList<OwnerNotice> closed, bool appSessions)
    {
        List<SignInEvent> rows = context.Model.FindEntityType(typeof(SignInEvent)) is null
            ? []
            : [.. closed.Select(notice => RowOf(notice, appSessions)).OfType<SignInEvent>()];
        context.AddRange(rows);
        try
        {
            await context.SaveChangesAsync(CancellationToken.None);
        }
        finally
        {
            foreach (var row in rows)
            {
                context.Entry(row).State = EntityState.Detached;
            }
        }
    }

    /// <param name="notice">The notice that was just closed</param>
    /// <param name="appSessions">The app has sessions of its own, whose emergency links write no row</param>
    /// <returns>Null when the event has its own row</returns>
    private static SignInEvent? RowOf(OwnerNotice notice, bool appSessions)
    {
        var writtenWhereItHappens = notice.Kind switch
        {
            OwnerSecurityNoticeKind.AppConnected or OwnerSecurityNoticeKind.AiAddressChanged
                or OwnerSecurityNoticeKind.PasskeyAdded or OwnerSecurityNoticeKind.PasskeyRemoved
                or OwnerSecurityNoticeKind.PasswordChanged or OwnerSecurityNoticeKind.AuthenticatorChanged
                or OwnerSecurityNoticeKind.RecoveryCodesRenewed => true,
            OwnerSecurityNoticeKind.EmergencyLinkCreated or OwnerSecurityNoticeKind.EmergencyLinkUsed => !appSessions,
            _ => false,
        };
        return writtenWhereItHappens ? null : new SignInEvent
        {
            Id = Guid.NewGuid(),
            OccurredUtc = notice.OccurredUtc,
            Kind = KindOf(notice),
            Outcome = SignInEventOutcome.Succeeded,
            DevicePlatform = DevicePlatform.Unknown,
            DeviceBrowser = DeviceBrowser.Other,
        };
    }

    private static SignInEventKind KindOf(OwnerNotice notice) =>
        notice.Kind == OwnerSecurityNoticeKind.ConversationRetentionShortened
        && int.TryParse(notice.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var days) && days <= MaxDays
            ? (SignInEventKind)((int)SignInEventKind.ShorterRetentionRead + days)
            : (SignInEventKind)((int)SignInEventKind.NoticeRead + (int)notice.Kind);
}
