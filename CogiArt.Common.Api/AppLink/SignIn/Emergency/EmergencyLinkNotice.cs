// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>A use of an emergency link the owner has not confirmed yet.</summary>
/// <param name="Id">Names the notice when it is confirmed</param>
/// <param name="UsedUtc">When the app was opened with the link</param>
public sealed record EmergencyLinkNotice(Guid Id, DateTime UsedUtc);
