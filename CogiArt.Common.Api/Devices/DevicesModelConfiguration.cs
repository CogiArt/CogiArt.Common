// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Devices.Store;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Devices;

/// <summary>
/// Maps the Devices area: <c>paired_device</c> with the token hash as fixed-length <c>character(64)</c> behind a unique index (the
/// lookup path of every device request), the owner indexed (list and active count), checks of the platform words against
/// <see cref="DevicePlatforms"/> and a non-empty scope; <c>device_event</c> with a fixed-length address hash and its time indexed.
/// </summary>
internal static class DevicesModelConfiguration
{
    private const string FixedHashType = "character(64)";
    private const string ListSeparator = ", ";
    private const string InFormat = "{0} IS NULL OR {0} IN ({1})";
    private const string OsColumn = "os";
    private const string ArchColumn = "arch";
    private const char Quote = '\'';

    internal static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PairedDevice>(entity =>
        {
            entity.ToTable(DevicesTables.PairedDevice, table =>
            {
                table.HasCheckConstraint(DevicesTables.OsCheckName, In(OsColumn, DevicePlatforms.Os));
                table.HasCheckConstraint(DevicesTables.ArchCheckName, In(ArchColumn, DevicePlatforms.Arch));
                table.HasCheckConstraint(DevicesTables.ScopeCheckName, DevicesTables.ScopeCheck);
            });
            entity.Property(device => device.TokenHash).HasColumnType(FixedHashType);
            entity.HasIndex(device => device.TokenHash).IsUnique().HasDatabaseName(DevicesTables.TokenHashIndex);
            entity.HasIndex(device => device.OwnerId);
        });
        modelBuilder.Entity<DeviceEvent>(entity =>
        {
            entity.ToTable(DevicesTables.DeviceEvent);
            entity.Property(row => row.IpHash).HasColumnType(FixedHashType);
            entity.HasIndex(row => row.OccurredUtc).HasDatabaseName(DevicesTables.EventTimeIndex);
        });
        modelBuilder.Entity<DeviceAuditKey>(entity =>
        {
            entity.ToTable(DevicesTables.DeviceAuditKey);
            entity.Property(key => key.Id).ValueGeneratedNever();
        });
    }

    private static string In(string column, IReadOnlyList<string> values) =>
        string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            InFormat,
            column,
            string.Join(ListSeparator, values.Select(value => Quote + value + Quote)));
}
