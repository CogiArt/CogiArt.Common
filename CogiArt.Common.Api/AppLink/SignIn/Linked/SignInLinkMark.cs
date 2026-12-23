// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// One row: the link whose revocation was already applied here, and when the last status question without a reference was asked.
/// </summary>
public class SignInLinkMark
{
    public const int SingleId = 1;

    public int Id { get; set; }

    public Guid? RevokedLinkId { get; set; }

    public DateTime? AskedUtc { get; set; }
}
