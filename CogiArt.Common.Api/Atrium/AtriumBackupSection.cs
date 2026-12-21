// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Atrium;

/// <summary>
/// Backup section of the registry.
/// </summary>
/// <param name="TargetDir">Folder holding the backups of all apps.</param>
/// <param name="RetentionDays">Days the nightly backups are kept.</param>
/// <param name="RecoveryKey">State of the recovery key.</param>
/// <param name="LastNightlySuccess">When the last complete nightly run finished, null if none yet.</param>
/// <param name="SecondTargetDir">Optional second place the finished backups are copied to.</param>
/// <param name="LastSecondCopy">When the last complete copy to the second place finished.</param>
public sealed record AtriumBackupSection(
    string TargetDir,
    int RetentionDays,
    AtriumRecoveryKeyInfo RecoveryKey,
    DateTimeOffset? LastNightlySuccess = null,
    string? SecondTargetDir = null,
    DateTimeOffset? LastSecondCopy = null);
