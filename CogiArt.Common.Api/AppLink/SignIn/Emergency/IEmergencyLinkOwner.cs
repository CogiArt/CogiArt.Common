// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>Whether the owner of this app signs in at the house, wherever the app keeps that.</summary>
public interface IEmergencyLinkOwner
{
    /// <returns>The reason why no link is given; null when one is</returns>
    Task<string?> RefusalAsync();
}
