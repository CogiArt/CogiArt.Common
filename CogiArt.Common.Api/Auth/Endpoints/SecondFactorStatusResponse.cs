// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>The state of the second factor for the security page; never a secret, a code or a hash.</summary>
/// <param name="TotpEnabled">True while a confirmed authenticator is set up</param>
/// <param name="TotpEnrolledUtc">When it was set up</param>
/// <param name="RecoveryCodesLeft">How many recovery codes are unused</param>
/// <param name="CanDisable">True when the authenticator may be removed (local mode only)</param>
/// <param name="ReplaceNeedsCurrentCode">True when replacing it or new recovery codes ask for a current code</param>
/// <param name="OwnProof">Told only when true: every sensitive action is proven on its own</param>
public sealed record SecondFactorStatusResponse(
    bool TotpEnabled, DateTime? TotpEnrolledUtc, int RecoveryCodesLeft, bool CanDisable, bool ReplaceNeedsCurrentCode,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool OwnProof = false);