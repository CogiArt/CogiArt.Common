// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>The state of a connected app at the source.</summary>
public enum AppLinkClientState
{
    Waiting,
    Active,
    Revoked,
}
