// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Atrium;

/// <summary>
/// What an app should tell its user about the shared Atrium installation.
/// </summary>
public enum AtriumNoticeKind
{
    RecoveryKeyMissing,
    NightlyBackupStale,
    PostgresMajorPending,
}
