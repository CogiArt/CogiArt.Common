// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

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

    /// <summary>The name of the source the open notices are about, kept because the link may be gone when they are handed over.</summary>
    [MaxLength(AppLinkLimits.NameLength)]
    public string? HouseName { get; set; }

    /// <summary>The notice of changed credentials the app has not taken yet; it keeps its id until then.</summary>
    public Guid? ChangeNoticeId { get; set; }

    public DateTime? ChangeNoticeUtc { get; set; }

    /// <summary>Since when, by this app's clock, the source counts as not reachable; null while it answers.</summary>
    public DateTime? SilentUtc { get; set; }

    /// <summary>The notice that the source cannot be reached, until the app has taken it.</summary>
    public Guid? SilentNoticeId { get; set; }

    /// <summary>The id of the notice that the source answers again; drawn with the silence, so it stays the same when repeated.</summary>
    public Guid? BackNoticeId { get; set; }
}
