// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Common.Api.Core.Notices;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// How far an app with sessions of its own has followed the source (one row): "sign out everywhere", the number of the owner's
/// credentials, and what the owner still has to be told.
/// </summary>
public class SignInOwnSignOutState
{
    public const int SingleId = 1;

    public int Id { get; set; }

    /// <summary>The link the values belong to: another link starts anew.</summary>
    public Guid LinkId { get; set; }

    /// <summary>The latest signal dealt with.</summary>
    public DateTime AppliedUtc { get; set; }

    /// <summary>When, by this app's clock, own sessions were last ended: the day without another such end starts here.</summary>
    public DateTime? OwnEndedUtc { get; set; }

    /// <summary>When, by this app's clock, the owner was last told that own sessions stayed open.</summary>
    public DateTime? KeptUtc { get; set; }

    /// <summary>The last number of the owner's credentials the source named for this link; null before the first one.</summary>
    public long? CredentialVersion { get; set; }

    /// <summary>
    /// The notice of changed credentials the app has not taken yet. A further change takes its place under a new id: the app may have
    /// stored the old one without the library learning of it. Every notice keeps the name of its source, because the link may be gone or
    /// another one when it is handed over.
    /// </summary>
    public Guid? ChangeNoticeId { get; set; }

    /// <summary>When the latest of the changes the notice stands for was learned.</summary>
    public DateTime? ChangeNoticeUtc { get; set; }

    [MaxLength(AppLinkLimits.NameLength)]
    public string? ChangeHouseName { get; set; }

    /// <summary>When a notice of changed credentials was last handed over for the first time: the next one waits an hour from here.</summary>
    public DateTime? ChangeTriedUtc { get; set; }

    /// <summary>The notice that the link was ended at the source, until the app has taken it.</summary>
    public Guid? EndedNoticeId { get; set; }

    public DateTime? EndedNoticeUtc { get; set; }

    [MaxLength(AppLinkLimits.NameLength)]
    public string? EndedHouseName { get; set; }

    /// <summary>Since when, by this app's clock, the source counts as silent; null while it answers as it should.</summary>
    public DateTime? SilentUtc { get; set; }

    /// <summary>
    /// What the silence is: <see cref="OwnerSecurityNoticeKind.HouseUnreachable"/> or
    /// <see cref="OwnerSecurityNoticeKind.HouseCredentialsNotNamed"/>.
    /// </summary>
    public OwnerSecurityNoticeKind? SilentKind { get; set; }

    [MaxLength(AppLinkLimits.NameLength)]
    public string? SilentHouseName { get; set; }

    /// <summary>The notice of the silence, until the app has taken it.</summary>
    public Guid? SilentNoticeId { get; set; }

    /// <summary>The id of the notice that the source answers again; drawn with the silence, so it stays the same when repeated.</summary>
    public Guid? BackNoticeId { get; set; }
}
