// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// The source this app is linked to; at most one row (<see cref="SingleId"/>). Token and link key are protected by the app's Data
/// Protection; the notes hold what the last apply did, without any key.
/// </summary>
public class AppLinkSource
{
    public const int SingleId = 1;

    public int Id { get; set; }

    public Guid LinkId { get; set; }

    [MaxLength(AppLinkLimits.ProtectedSecretLength)]
    public string SourceAddress { get; set; } = string.Empty;

    [MaxLength(AppLinkLimits.NameLength)]
    public string SourceName { get; set; } = string.Empty;

    [MaxLength(AppLinkLimits.ProtectedSecretLength)]
    public string? ProtectedToken { get; set; }

    [MaxLength(AppLinkLimits.ProtectedSecretLength)]
    public string? ProtectedLinkKey { get; set; }

    /// <summary>
    /// The link root attested as one to a source on the same server. Bound to that link: written only by the pairing step root runs,
    /// cleared by every connect through the web.
    /// </summary>
    public Guid? SameServerLinkId { get; set; }

    /// <summary>The rule for every call that carries this link's token, decided while the row is at hand: the row may be gone when the
    /// call is made.</summary>
    internal bool ThisMachineOnly => SameServerLinkId == LinkId;

    public AppLinkLinkState State { get; set; }

    public DateTime? LastCheckUtc { get; set; }

    public DateTime? LastSuccessUtc { get; set; }

    public AppLinkProblem Problem { get; set; }

    [MaxLength(AppLinkLimits.HashLength)]
    public string? ContentTag { get; set; }

    public string? Notes { get; set; }
}
