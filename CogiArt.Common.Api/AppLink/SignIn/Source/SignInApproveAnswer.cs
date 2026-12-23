// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>
/// The answer of <see cref="SignInRoutes.Approve"/>. The release value is only given with done; not a record, so nothing prints it.
/// </summary>
public sealed class SignInApproveAnswer
{
    public string Status { get; init; } = SignInApproveStatuses.Refused;

    public string? Release { get; init; }
}
