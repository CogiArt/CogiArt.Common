// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>New recovery codes: the only answer that shows them. The string form never prints them.</summary>
/// <param name="RecoveryCodes">The codes in clear</param>
public sealed record RecoveryCodesResponse(IReadOnlyList<string> RecoveryCodes)
{
    public override string ToString() => nameof(RecoveryCodesResponse);
}