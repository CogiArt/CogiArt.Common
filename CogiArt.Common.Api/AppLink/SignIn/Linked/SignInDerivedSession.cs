// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// Marks an owner session as derived from the source's sign-in; this row, not the session's method, is the authority for that.
/// </summary>
public class SignInDerivedSession
{
    public Guid SessionId { get; set; }

    public Guid LinkId { get; set; }

    public Guid AttemptId { get; set; }

    public SignInKind Kind { get; set; }

    /// <summary>The hash of the attempt cookie's verifier: only the browser that holds it may end the session through that cookie.</summary>
    [MaxLength(AppLinkLimits.HashLength)]
    public string VerifierHash { get; set; } = string.Empty;

    [MaxLength(AppLinkLimits.ProtectedSecretLength)]
    public string ProtectedReference { get; set; } = string.Empty;

    /// <summary>The last time the source said it lives.</summary>
    public DateTime ConfirmedUtc { get; set; }

    /// <summary>The source session's absolute end, on this clock; only ever shortened.</summary>
    public DateTime SourceEndsUtc { get; set; }

    public DateTime? AskedUtc { get; set; }
}
