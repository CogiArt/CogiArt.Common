// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Tokens;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>The failure brake of the link token and the exchange.</summary>
/// <param name="time">The clock</param>
/// <param name="logger">Receives one warning per filled window</param>
public sealed class AppLinkFailureBrake(TimeProvider time, ILogger<AppLinkFailureBrake> logger)
    : KcBearerFailureBrake(Read, Area, time, logger)
{
    private const string Area = "App link";

    private static KcBearerBrakeLimits Read() =>
        new(
            AppLinkLimits.FailedPerClient, AppLinkLimits.FailedMalformedGlobal, AppLinkLimits.FailedLookupsGlobal,
            AppLinkLimits.BrakeWindowSeconds, AppLinkLimits.MaxTrackedClients);
}
