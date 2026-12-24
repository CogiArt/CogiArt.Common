// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core;

/// <summary>Exit codes that mean the same for every command of the library.</summary>
public static class KcCommandExitCodes
{
    /// <summary>The database is of a version before what the command needs: repeat it after the first start of the new version.</summary>
    public const int RepeatAfterStart = 8;
}
