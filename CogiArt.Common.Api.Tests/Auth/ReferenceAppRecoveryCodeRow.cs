// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// One <c>owner_recovery_code</c> row as the reference app wrote it (hash of the normalized code only).
/// </summary>
/// <param name="Id">The row id</param>
/// <param name="OwnerId">The owner row id</param>
/// <param name="CodeHash">The password hash of the normalized code</param>
/// <param name="CreatedUtc">The creation time</param>
public sealed record ReferenceAppRecoveryCodeRow(Guid Id, int OwnerId, string CodeHash, DateTime CreatedUtc);
