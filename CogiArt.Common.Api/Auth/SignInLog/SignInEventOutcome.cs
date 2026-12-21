// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.SignInLog;

/// <summary>
/// How the recorded step ended. A lock row is <c>Failed</c>, like the failed attempt that set it. The reference app adds its own outcomes
/// from 2 on (the database accepts any number from 0). Stored as a small integer: never renumber.
/// </summary>
public enum SignInEventOutcome : short
{
    Succeeded = 0,
    Failed = 1,
}