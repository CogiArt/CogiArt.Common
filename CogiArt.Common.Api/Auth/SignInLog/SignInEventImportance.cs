// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core.Notices;

namespace CogiArt.Common.Api.Auth.SignInLog;

/// <summary>
/// Which rows of the sign-in log are listed apart as the events that matter: succeeded sign-ins (not the ones passed on by a linked
/// source), changes to the ways in, connections of apps, changes and agreements about where data goes, emergency links, and the
/// notice rows about the house, a shorter keeping time and emergency links.
/// </summary>
internal static class SignInEventImportance
{
    private const int ShorterRetentionKinds = 1_000;

    private static readonly SignInEventKind[] Kinds =
    [
        SignInEventKind.Setup, SignInEventKind.PasswordChange, SignInEventKind.TotpEnabled, SignInEventKind.TotpDisabled,
        SignInEventKind.RecoveryCodesRenewed, SignInEventKind.PasskeyAdded, SignInEventKind.PasskeyRemoved, SignInEventKind.SignInReset,
        SignInEventKind.AppConnected, SignInEventKind.EmergencyLinkCreated, SignInEventKind.EmergencyLinkUsed,
        SignInEventKind.SignInTakenOver, SignInEventKind.AiAddressChanged, SignInEventKind.CloudConsentGiven,
        NoticeRow(OwnerSecurityNoticeKind.ConnectedToHouse), NoticeRow(OwnerSecurityNoticeKind.HouseCredentialsChanged),
        NoticeRow(OwnerSecurityNoticeKind.HouseLinkEnded), NoticeRow(OwnerSecurityNoticeKind.ConversationRetentionShortened),
        NoticeRow(OwnerSecurityNoticeKind.EmergencyLinkCreated), NoticeRow(OwnerSecurityNoticeKind.EmergencyLinkUsed),
    ];

    internal static readonly Expression<Func<SignInEvent, bool>> Matters = entry =>
        entry.Outcome == SignInEventOutcome.Succeeded
        && ((entry.Kind == SignInEventKind.SignIn && entry.Method != OwnerAuthMethod.Linked)
            || Kinds.Contains(entry.Kind)
            || ((int)entry.Kind >= (int)SignInEventKind.ShorterRetentionRead
                && (int)entry.Kind < (int)SignInEventKind.ShorterRetentionRead + ShorterRetentionKinds));

    private static SignInEventKind NoticeRow(OwnerSecurityNoticeKind kind) =>
        (SignInEventKind)((int)SignInEventKind.NoticeRead + (int)kind);
}
