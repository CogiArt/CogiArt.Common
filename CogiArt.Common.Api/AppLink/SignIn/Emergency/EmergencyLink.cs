// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>
/// A link that opens this app once while the house cannot sign the owner in. Only the hash of its value is kept. A used row is also
/// the owner's notice: it stays until the owner has seen it.
/// </summary>
public class EmergencyLink
{
    public Guid Id { get; set; }

    [MaxLength(SignInRandomValue.HashLength)]
    public string ValueHash { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }

    public DateTime ExpiresUtc { get; set; }

    /// <summary>
    /// Ended before it was used: by a newer link, a normal sign-in, a sign-out everywhere, a reset or root. In an app with sessions of its
    /// own also when the session of a used link ended early.
    /// </summary>
    public DateTime? InvalidatedUtc { get; set; }

    public DateTime? UsedUtc { get; set; }

    /// <summary>The session its use opened. No foreign key: the row outlives the session.</summary>
    public Guid? SessionId { get; set; }

    /// <summary>When the house confirmed that it knows of the use.</summary>
    public DateTime? ReportedUtc { get; set; }

    /// <summary>When the owner confirmed the notice in an unrestricted session.</summary>
    public DateTime? SeenUtc { get; set; }

    public override string ToString() => nameof(EmergencyLink);
}
