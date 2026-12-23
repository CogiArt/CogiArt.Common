// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>Whether a shared section is held, or the link has no right to it and has to be made again.</summary>
public enum AppLinkSharedSectionState
{
    Held,
    NotGranted,
}
