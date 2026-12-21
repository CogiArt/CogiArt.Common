// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Maintenance;

/// <summary>What one sweep deleted.</summary>
/// <param name="Events">Sign-in log rows past their retention</param>
/// <param name="Sessions">Sessions that ended before their retention</param>
/// <param name="ThrottleRows">Stale brake rows</param>
public sealed record AuthSweepResult(int Events, int Sessions, int ThrottleRows);