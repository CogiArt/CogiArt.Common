// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>A sign-out of a derived session the source has not confirmed yet.</summary>
public class SignInPendingSignOff
{
    public Guid Id { get; set; }

    public Guid LinkId { get; set; }

    public Guid AttemptId { get; set; }

    public SignInKind Kind { get; set; }

    [MaxLength(AppLinkLimits.ProtectedSecretLength)]
    public string ProtectedReference { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }
}
