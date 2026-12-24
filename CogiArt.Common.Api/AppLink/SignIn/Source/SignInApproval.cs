// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>
/// One yes of the source: for one attempt of one link, given by one session. Only hashes of the verifier, the release value and the
/// session reference are stored.
/// </summary>
public class SignInApproval
{
    public Guid Id { get; set; }

    public Guid LinkId { get; set; }

    public Guid AttemptId { get; set; }

    public SignInKind Kind { get; set; }

    [MaxLength(AppLinkLimits.HashLength)]
    public string VerifierHash { get; set; } = string.Empty;

    [MaxLength(AppLinkLimits.HashLength)]
    public string ReleaseValueHash { get; set; } = string.Empty;

    [MaxLength(AppLinkLimits.NameLength)]
    public string SessionId { get; set; } = string.Empty;

    [MaxLength(AppLinkLimits.HashLength)]
    public string? ReferenceHash { get; set; }

    /// <summary>The session that approved was a restricted one.</summary>
    public bool Restricted { get; set; }

    public DateTime ApprovedUtc { get; set; }

    public DateTime? CollectedUtc { get; set; }

    public DateTime? EndedUtc { get; set; }
}
