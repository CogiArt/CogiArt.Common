// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth;

/// <summary>
/// Marks an endpoint a session restricted to the recovery way may use although it carries the recovery gate
/// (<see cref="KcRecoveryRestriction.AllowRecoveryRestrictedSession"/>).
/// </summary>
public sealed class KcRecoveryAllowedMetadata
{
    public static readonly KcRecoveryAllowedMetadata Instance = new(alsoEmergencyLink: true);

    /// <summary>For a session after a recovery code, not for one an emergency link opened.</summary>
    public static readonly KcRecoveryAllowedMetadata ExceptEmergencyLink = new(alsoEmergencyLink: false);

    private KcRecoveryAllowedMetadata(bool alsoEmergencyLink) => AlsoEmergencyLink = alsoEmergencyLink;

    public bool AlsoEmergencyLink { get; }
}
