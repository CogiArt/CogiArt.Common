// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices;

/// <summary>
/// The pre-auth brake of the device token sign-in (the MCP brake's numbers): failures per client address within
/// <see cref="FailureWindowSeconds"/>, malformed tokens and failed lookups over all clients, the wait after a failed lookup above the
/// lookup ceiling, and how many addresses are tracked.
/// </summary>
public sealed class KcDevicesBrakeOptions
{
    public const int DefaultFailedSignInsPerAddress = 20;
    public const int DefaultFailedSignInsGlobal = 200;
    public const int LookupCeilingFactor = 10;
    public const int DefaultFailedLookupsGlobal = DefaultFailedSignInsGlobal * LookupCeilingFactor;
    public const int DefaultFailureWindowSeconds = 60;
    public const int DefaultFailedLookupDelayMilliseconds = 1000;
    public const int DefaultMaxTrackedAddresses = 10_000;

    public int FailedSignInsPerAddress { get; set; } = DefaultFailedSignInsPerAddress;

    public int FailedSignInsGlobal { get; set; } = DefaultFailedSignInsGlobal;

    public int FailedLookupsGlobal { get; set; } = DefaultFailedLookupsGlobal;

    public int FailureWindowSeconds { get; set; } = DefaultFailureWindowSeconds;

    public int FailedLookupDelayMilliseconds { get; set; } = DefaultFailedLookupDelayMilliseconds;

    public int MaxTrackedAddresses { get; set; } = DefaultMaxTrackedAddresses;

    internal bool AreValid() =>
        FailedSignInsPerAddress > 0 && FailedSignInsGlobal > 0 && FailedLookupsGlobal > 0 && FailureWindowSeconds > 0
        && FailedLookupDelayMilliseconds >= 0 && MaxTrackedAddresses > 0;
}
