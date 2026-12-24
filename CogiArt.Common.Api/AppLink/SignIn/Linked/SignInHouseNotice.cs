// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>An open notice about the source: that the owner's credentials there changed, or that the link was ended there.</summary>
/// <param name="NoticeId">Names the notice</param>
/// <param name="HouseName">The name of the source</param>
/// <param name="OccurredUtc">When this app learned of it, by its own clock</param>
public sealed record SignInHouseNotice(Guid NoticeId, string HouseName, DateTime OccurredUtc);
