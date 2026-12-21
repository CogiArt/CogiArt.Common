// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Tokens;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Devices.Auth;

/// <summary>
/// The in-memory pre-auth brake of the device token sign-in (the MCP brake's rule, its own windows and numbers from
/// <see cref="KcDevicesOptions.Brake"/>).
/// </summary>
/// <param name="options">The brake numbers</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives the brake's warnings</param>
public sealed class DevicesFailureBrake(IOptions<CogiArtCommonOptions> options, TimeProvider time, ILogger<DevicesFailureBrake> logger)
    : KcBearerFailureBrake(() => LimitsOf(options.Value.Devices.Brake), AreaName, time, logger)
{
    public const string AreaName = "Device";

    private static KcBearerBrakeLimits LimitsOf(KcDevicesBrakeOptions brake) =>
        new(brake.FailedSignInsPerAddress, brake.FailedSignInsGlobal, brake.FailedLookupsGlobal, brake.FailureWindowSeconds, brake.MaxTrackedAddresses);
}
