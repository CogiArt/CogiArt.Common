// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>The result of creating a link code.</summary>
public enum AppLinkCodeOutcome
{
    Created,
    SettingsLocked,
    IsLinked,
    UnknownSection,
}
