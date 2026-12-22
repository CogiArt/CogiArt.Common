// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Tokens;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>
/// The failure brake of the anonymous exchange, apart from the link token's: failed exchanges never lock a linked app out of its
/// fetches and the other way round.
/// </summary>
/// <param name="time">The clock</param>
/// <param name="logger">Receives one warning per filled window</param>
public sealed class AppLinkExchangeBrake(TimeProvider time, ILogger<AppLinkExchangeBrake> logger)
    : KcBearerFailureBrake(AppLinkFailureBrake.Read, Area, time, logger)
{
    private const string Area = "App link exchange";
}
