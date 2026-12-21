// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Throttle;

/// <summary>
/// One counter an attempt counts on: its key in <c>auth_throttle</c>, its rule and the scope it protects.
/// </summary>
/// <param name="Key">The row key, for example <c>pw:global</c></param>
/// <param name="Policy">The rule of the counter</param>
/// <param name="Scope">What a lock of this counter closes</param>
public sealed record AuthThrottleCounter(string Key, AuthThrottlePolicy Policy, AuthThrottleScope Scope);