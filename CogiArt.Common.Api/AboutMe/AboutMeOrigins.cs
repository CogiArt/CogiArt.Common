// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>Where a fact came from. Nothing but the owner's own pages writes one.</summary>
public static class AboutMeOrigins
{
    public const string Owner = "owner";

    /// <summary>Suggested by an app and confirmed by the owner.</summary>
    public const string Confirmed = "confirmed";
}
