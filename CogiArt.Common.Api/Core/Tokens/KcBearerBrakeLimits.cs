// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core.Tokens;

/// <summary>
/// The numbers of one bearer failure brake (<see cref="KcBearerFailureBrake"/>).
/// </summary>
/// <param name="FailedPerClient">Failures of one client within a window that block it until the window ends</param>
/// <param name="FailedMalformedGlobal">Malformed tokens over all clients within a window above which malformed tokens are refused</param>
/// <param name="FailedLookupsGlobal">Failed lookups of well-formed tokens over all clients within a window above which a failing lookup is answered 429</param>
/// <param name="WindowSeconds">The length of every window, from its first failure</param>
/// <param name="MaxTrackedClients">How many client keys are counted at most</param>
public sealed record KcBearerBrakeLimits(int FailedPerClient, int FailedMalformedGlobal, int FailedLookupsGlobal, int WindowSeconds, int MaxTrackedClients);
