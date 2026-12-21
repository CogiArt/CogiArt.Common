// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>
/// One row of the sign-in log as the owner sees it: never a session id, only whether the row belongs to the current session. Kinds,
/// outcomes, methods and devices are their numbers (apps add kinds from 20 on).
/// </summary>
/// <param name="OccurredUtc">When it happened</param>
/// <param name="Kind">What happened</param>
/// <param name="Outcome">0 succeeded, 1 failed</param>
/// <param name="Method">The sign-in method, when one applies</param>
/// <param name="Ip">The client address, when known</param>
/// <param name="DevicePlatform">The platform from the closed vocabulary</param>
/// <param name="DeviceBrowser">The browser from the closed vocabulary</param>
/// <param name="CurrentSession">True when the row concerns the session of this request</param>
public sealed record SignInEventItem(
    DateTime OccurredUtc, int Kind, int Outcome, int? Method, string? Ip, int DevicePlatform, int DeviceBrowser, bool CurrentSession);