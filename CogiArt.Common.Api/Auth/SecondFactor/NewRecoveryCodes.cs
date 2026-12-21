// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;

namespace CogiArt.Common.Api.Auth.SecondFactor;

/// <summary>A new set of recovery codes. The string form never prints the codes.</summary>
/// <param name="Plain">The codes in clear, for the one answer that shows them</param>
/// <param name="Rows">The rows to store, with hashes only</param>
public sealed record NewRecoveryCodes(IReadOnlyList<string> Plain, IReadOnlyList<OwnerRecoveryCode> Rows)
{
    public override string ToString() => nameof(NewRecoveryCodes);
}