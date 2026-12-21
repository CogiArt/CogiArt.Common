// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth;

/// <summary>
/// Marks an endpoint that carries the recovery gate (<see cref="KcRecoveryRestriction.RequireUnrestrictedOwnerSession"/>), so a guard
/// test or <see cref="KcRecoveryRestriction.Ungated"/> can see it.
/// </summary>
public sealed class KcRecoveryGateMetadata
{
    public static readonly KcRecoveryGateMetadata Instance = new();

    private KcRecoveryGateMetadata()
    {
    }
}
