// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>How far an app with sessions of its own has followed "sign out everywhere" of the source (one row).</summary>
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
}
