// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace CogiArt.Common.Api.Atrium;

/// <summary>
/// Derives the notices an app shows from the registry: no recovery key yet, the nightly backup is older than 26 hours (or never ran),
/// and a postponed PostgreSQL major that lists this app as too old.
/// </summary>
public static class AtriumNotices
{
    public static IReadOnlyList<AtriumNotice> From(AtriumRegistryDocument registry, string appId, DateTimeOffset now)
    {
        var notices = new List<AtriumNotice>();
        if (registry.Backup.RecoveryKey.State == AtriumRecoveryKeyState.Missing)
        {
            notices.Add(new AtriumNotice(AtriumNoticeKind.RecoveryKeyMissing, "No recovery key yet; backups cannot be restored on another computer."));
        }

        var last = registry.Backup.LastNightlySuccess;
        if (last is null || now - last.Value > TimeSpan.FromHours(AtriumDefaults.NightlyStaleHours))
        {
            notices.Add(new AtriumNotice(AtriumNoticeKind.NightlyBackupStale, "The last complete nightly backup is older than 26 hours or missing."));
        }

        if (registry.Postgres.PendingMajor is { } pending && pending.AppsBelow.Contains(appId, StringComparer.Ordinal))
        {
            notices.Add(new AtriumNotice(
                AtriumNoticeKind.PostgresMajorPending,
                string.Create(CultureInfo.InvariantCulture, $"PostgreSQL {pending.Major} waits for an update of this app.")));
        }

        return notices;
    }
}
