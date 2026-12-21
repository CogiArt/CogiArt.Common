// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Devices.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The Devices tables: <c>paired_device</c> with the column names and lengths of the reference app's <c>vault_device</c> where they
/// exist, a fixed-length unique token hash, the owner indexed, the platform checks built from the known lists; <c>device_event</c> (the
/// audit rows) with a fixed-length address hash and the time indexed. The model check knows both tables.
/// </summary>
[TestFixture]
public class DevicesModelNameTests
{
    [Test]
    public void Paired_device_names_and_types()
    {
        var entity = Entity<PairedDevice>();
        var table = StoreObjectIdentifier.Table("paired_device");

        entity.GetTableName().ShouldBe("paired_device");
        entity.FindPrimaryKey().ShouldNotBeNull().GetName().ShouldBe("pk_paired_device");
        Column(entity, nameof(PairedDevice.Id), table).ShouldBe(("id", "uuid", false));
        Column(entity, nameof(PairedDevice.OwnerId), table).ShouldBe(("owner_id", "integer", false));
        Column(entity, nameof(PairedDevice.Name), table).ShouldBe(("name", "character varying(60)", false));
        Column(entity, nameof(PairedDevice.Label), table).ShouldBe(("label", "character varying(40)", true));
        Column(entity, nameof(PairedDevice.Os), table).ShouldBe(("os", "character varying(16)", true));
        Column(entity, nameof(PairedDevice.Arch), table).ShouldBe(("arch", "character varying(16)", true));
        Column(entity, nameof(PairedDevice.TokenHash), table).ShouldBe(("token_hash", "character(64)", false));
        Column(entity, nameof(PairedDevice.DisplaySuffix), table).ShouldBe(("display_suffix", "character varying(4)", false));
        Column(entity, nameof(PairedDevice.Scope), table).ShouldBe(("scope", "character varying(50)", false));
        Column(entity, nameof(PairedDevice.Origin), table).ShouldBe(("origin", "character varying(100)", true));
        Column(entity, nameof(PairedDevice.LastSeenIp), table).ShouldBe(("last_seen_ip", "character varying(45)", true));
        Column(entity, nameof(PairedDevice.CreatedUtc), table).ShouldBe(("created_utc", "timestamp with time zone", false));
        Column(entity, nameof(PairedDevice.LastUsedUtc), table).ShouldBe(("last_used_utc", "timestamp with time zone", true));
        Column(entity, nameof(PairedDevice.RevokedUtc), table).ShouldBe(("revoked_utc", "timestamp with time zone", true));
        var indexes = entity.GetIndexes().ToDictionary(index => index.GetDatabaseName()!);
        indexes.Keys.ShouldBe(["ux_paired_device_token_hash", "ix_paired_device_owner_id"], ignoreOrder: true);
        indexes["ux_paired_device_token_hash"].IsUnique.ShouldBeTrue();
        entity.GetCheckConstraints().Select(check => check.Name).ShouldBe(
            ["ck_paired_device_os", "ck_paired_device_arch", "ck_paired_device_scope"], ignoreOrder: true);
        entity.GetCheckConstraints().Single(check => check.Name == "ck_paired_device_os").Sql.ShouldContain("'win'");
    }

    [Test]
    public void Device_event_names_and_types()
    {
        var entity = Entity<DeviceEvent>();
        var table = StoreObjectIdentifier.Table("device_event");

        entity.GetTableName().ShouldBe("device_event");
        Column(entity, nameof(DeviceEvent.Id), table).ShouldBe(("id", "uuid", false));
        Column(entity, nameof(DeviceEvent.OccurredUtc), table).ShouldBe(("occurred_utc", "timestamp with time zone", false));
        Column(entity, nameof(DeviceEvent.Kind), table).ShouldBe(("kind", "smallint", false));
        Column(entity, nameof(DeviceEvent.DeviceId), table).ShouldBe(("device_id", "uuid", true));
        Column(entity, nameof(DeviceEvent.DeviceName), table).ShouldBe(("device_name", "character varying(60)", true));
        Column(entity, nameof(DeviceEvent.IpHash), table).ShouldBe(("ip_hash", "character(64)", true));
        entity.GetIndexes().Select(index => index.GetDatabaseName()).ShouldBe(["ix_device_event_occurred_utc"]);
        entity.GetForeignKeys().ShouldBeEmpty();
    }

    [Test]
    public void Device_audit_key_names_and_types()
    {
        var entity = Entity<DeviceAuditKey>();
        var table = StoreObjectIdentifier.Table("device_audit_key");

        entity.GetTableName().ShouldBe("device_audit_key");
        Column(entity, nameof(DeviceAuditKey.Id), table).ShouldBe(("id", "smallint", false));
        Column(entity, nameof(DeviceAuditKey.ProtectedKey), table).ShouldBe(("protected_key", "text", false));
        Column(entity, nameof(DeviceAuditKey.CreatedUtc), table).ShouldBe(("created_utc", "timestamp with time zone", false));
    }

    [Test]
    public void The_model_check_knows_the_devices_tables()
    {
        using var withDevices = TestDatabase.CreateDevicesContext();
        using var without = new AuthOnlyTestDbContext(
            new DbContextOptionsBuilder<AuthOnlyTestDbContext>().UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options);

        CogiArtCommonModelCheck.Mismatches(withDevices.Model, false, false, false, true, devicesEnabled: true).ShouldBeEmpty();
        CogiArtCommonModelCheck.Mismatches(withDevices.Model, false, false, false, true, devicesEnabled: false)
            .ShouldBe([CogiArtCommonModelCheck.DevicesTablesWithoutAreaMessage]);
        CogiArtCommonModelCheck.Mismatches(without.Model, false, false, false, true, devicesEnabled: true)
            .ShouldBe([CogiArtCommonModelCheck.DevicesWithoutTablesMessage]);
    }

    private static IEntityType Entity<TEntity>()
    {
        using var context = TestDatabase.CreateDevicesContext();
        return context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(TEntity)).ShouldNotBeNull();
    }

    private static (string? Name, string? Type, bool Nullable) Column(IEntityType entity, string property, StoreObjectIdentifier table)
    {
        var column = entity.FindProperty(property).ShouldNotBeNull();
        return (column.GetColumnName(table), column.GetColumnType(), column.IsColumnNullable(table));
    }
}
