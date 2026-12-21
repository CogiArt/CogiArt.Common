// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.Throttle;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The Auth tables keep the names of the reference app's tables (<c>owner_account</c>, <c>owner_session</c>, <c>owner_recovery_code</c>,
/// <c>auth_throttle</c>, <c>sign_in_event</c>), their columns, check constraints, indexes and cascades, so the reference app switches
/// without a data migration. The kinds, outcomes and methods of the log are open upwards (<c>&gt;= 0</c>), so an app adds its own.
/// </summary>
[TestFixture]
public class AuthModelNameTests
{
    private const string Utc = "timestamp with time zone";

    [Test]
    public void Owner_account_names_and_types()
    {
        var entity = Entity<OwnerAccount>();
        var table = StoreObjectIdentifier.Table("owner_account");
        entity.GetTableName().ShouldBe("owner_account");
        Column(entity, nameof(OwnerAccount.Id), table).ShouldBe(("id", "integer", false));
        Column(entity, nameof(OwnerAccount.PasswordHash), table).ShouldBe(("password_hash", "character varying(500)", false));
        Column(entity, nameof(OwnerAccount.CreatedUtc), table).ShouldBe(("created_utc", Utc, false));
        Column(entity, nameof(OwnerAccount.PasswordChangedUtc), table).ShouldBe(("password_changed_utc", Utc, false));
        Column(entity, nameof(OwnerAccount.ProtectedTotpSecret), table).ShouldBe(("protected_totp_secret", "character varying(4000)", true));
        Column(entity, nameof(OwnerAccount.TotpLastStep), table).ShouldBe(("totp_last_step", "bigint", true));
        Column(entity, nameof(OwnerAccount.TotpEnrolledUtc), table).ShouldBe(("totp_enrolled_utc", Utc, true));
        entity.FindProperty(nameof(OwnerAccount.Id))!.ValueGenerated.ShouldBe(ValueGenerated.Never);
        Checks(entity).ShouldBe(["ck_owner_account_single_row", "ck_owner_account_totp"], ignoreOrder: true);
        entity.GetCheckConstraints().Single(check => check.Name == "ck_owner_account_single_row").Sql.ShouldBe("id = 1");
    }

    [Test]
    public void Owner_session_names_types_and_rules()
    {
        var entity = Entity<OwnerSession>();
        var table = StoreObjectIdentifier.Table("owner_session");
        entity.GetTableName().ShouldBe("owner_session");
        Column(entity, nameof(OwnerSession.Id), table).ShouldBe(("id", "uuid", false));
        Column(entity, nameof(OwnerSession.OwnerId), table).ShouldBe(("owner_id", "integer", false));
        Column(entity, nameof(OwnerSession.TokenHash), table).ShouldBe(("token_hash", "character(64)", false));
        Column(entity, nameof(OwnerSession.AuthMethod), table).ShouldBe(("auth_method", "smallint", false));
        Column(entity, nameof(OwnerSession.CreatedUtc), table).ShouldBe(("created_utc", Utc, false));
        Column(entity, nameof(OwnerSession.LastSeenUtc), table).ShouldBe(("last_seen_utc", Utc, false));
        Column(entity, nameof(OwnerSession.AuthenticatedUtc), table).ShouldBe(("authenticated_utc", Utc, false));
        Column(entity, nameof(OwnerSession.IdleExpiresUtc), table).ShouldBe(("idle_expires_utc", Utc, false));
        Column(entity, nameof(OwnerSession.AbsoluteExpiresUtc), table).ShouldBe(("absolute_expires_utc", Utc, false));
        Column(entity, nameof(OwnerSession.DevicePlatform), table).ShouldBe(("device_platform", "smallint", false));
        Column(entity, nameof(OwnerSession.DeviceBrowser), table).ShouldBe(("device_browser", "smallint", false));
        Column(entity, nameof(OwnerSession.CreatedIp), table).ShouldBe(("created_ip", "character varying(45)", true));
        Column(entity, nameof(OwnerSession.RevokedUtc), table).ShouldBe(("revoked_utc", Utc, true));
        Column(entity, nameof(OwnerSession.RecoveryRestricted), table).ShouldBe(("recovery_restricted", "boolean", false));
        Indexes(entity).ShouldBe(["ix_owner_session_token_hash", "ix_owner_session_owner_id"], ignoreOrder: true);
        entity.GetIndexes().Single(index => index.GetDatabaseName() == "ix_owner_session_token_hash").IsUnique.ShouldBeTrue();
        Checks(entity).ShouldBe(
            ["ck_owner_session_auth_method", "ck_owner_session_device_platform", "ck_owner_session_device_browser", "ck_owner_session_expiry",
                "ck_owner_session_token_hash"],
            ignoreOrder: true);
        CascadesToOwner(entity);
    }

    [Test]
    public void Owner_recovery_code_names_and_types()
    {
        var entity = Entity<OwnerRecoveryCode>();
        var table = StoreObjectIdentifier.Table("owner_recovery_code");
        entity.GetTableName().ShouldBe("owner_recovery_code");
        Column(entity, nameof(OwnerRecoveryCode.Id), table).ShouldBe(("id", "uuid", false));
        Column(entity, nameof(OwnerRecoveryCode.OwnerId), table).ShouldBe(("owner_id", "integer", false));
        Column(entity, nameof(OwnerRecoveryCode.CodeHash), table).ShouldBe(("code_hash", "character varying(500)", false));
        Column(entity, nameof(OwnerRecoveryCode.CreatedUtc), table).ShouldBe(("created_utc", Utc, false));
        Column(entity, nameof(OwnerRecoveryCode.UsedUtc), table).ShouldBe(("used_utc", Utc, true));
        Indexes(entity).ShouldBe(["ix_owner_recovery_code_owner_id"]);
        CascadesToOwner(entity);
    }

    [Test]
    public void Auth_throttle_names_and_types()
    {
        var entity = Entity<AuthThrottleEntry>();
        var table = StoreObjectIdentifier.Table("auth_throttle");
        entity.GetTableName().ShouldBe("auth_throttle");
        entity.FindPrimaryKey().ShouldNotBeNull().GetName().ShouldBe("pk_auth_throttle");
        Column(entity, nameof(AuthThrottleEntry.Key), table).ShouldBe(("key", "character varying(100)", false));
        Column(entity, nameof(AuthThrottleEntry.Failures), table).ShouldBe(("failures", "integer", false));
        Column(entity, nameof(AuthThrottleEntry.WindowStartUtc), table).ShouldBe(("window_start_utc", Utc, false));
        Column(entity, nameof(AuthThrottleEntry.LockedUntilUtc), table).ShouldBe(("locked_until_utc", Utc, true));
        Column(entity, nameof(AuthThrottleEntry.LockLevel), table).ShouldBe(("lock_level", "integer", false));
        Checks(entity).ShouldBe(["ck_auth_throttle_counts"]);
    }

    [Test]
    public void Sign_in_event_names_types_and_open_kinds()
    {
        var entity = Entity<SignInEvent>();
        var table = StoreObjectIdentifier.Table("sign_in_event");
        entity.GetTableName().ShouldBe("sign_in_event");
        Column(entity, nameof(SignInEvent.Id), table).ShouldBe(("id", "uuid", false));
        Column(entity, nameof(SignInEvent.OccurredUtc), table).ShouldBe(("occurred_utc", Utc, false));
        Column(entity, nameof(SignInEvent.Kind), table).ShouldBe(("kind", "smallint", false));
        Column(entity, nameof(SignInEvent.Outcome), table).ShouldBe(("outcome", "smallint", false));
        Column(entity, nameof(SignInEvent.Method), table).ShouldBe(("method", "smallint", true));
        Column(entity, nameof(SignInEvent.Ip), table).ShouldBe(("ip", "character varying(45)", true));
        Column(entity, nameof(SignInEvent.DevicePlatform), table).ShouldBe(("device_platform", "smallint", false));
        Column(entity, nameof(SignInEvent.DeviceBrowser), table).ShouldBe(("device_browser", "smallint", false));
        Column(entity, nameof(SignInEvent.SessionId), table).ShouldBe(("session_id", "uuid", true));
        Indexes(entity).ShouldBe(["ix_sign_in_event_occurred_utc"]);
        entity.GetForeignKeys().ShouldBeEmpty();
        var checks = entity.GetCheckConstraints().ToDictionary(check => check.Name!, check => check.Sql);
        checks["ck_sign_in_event_kind"].ShouldBe("kind >= 0");
        checks["ck_sign_in_event_outcome"].ShouldBe("outcome >= 0");
        checks["ck_sign_in_event_method"].ShouldBe("method IS NULL OR method >= 0");
        checks.Keys.ShouldContain("ck_sign_in_event_device_platform");
        checks.Keys.ShouldContain("ck_sign_in_event_device_browser");
    }

    [Test]
    public void The_kinds_keep_the_reference_numbers()
    {
        ((short)SignInEventKind.SignIn).ShouldBe((short)0);
        ((short)SignInEventKind.SignInReset).ShouldBe((short)10);
        ((short)SignInEventKind.SecondFactorRefused).ShouldBe((short)16);
        ((short)SignInEventKind.LocksLifted).ShouldBe((short)19);
        ((short)SignInEventKind.FirstAppKind).ShouldBe((short)20);
        ((short)OwnerAuthMethod.Passkey).ShouldBe((short)3);
        ((short)SignInEventOutcome.Failed).ShouldBe((short)1);
    }

    [Test]
    public void The_narrow_test_contexts_have_no_auth_table()
    {
        using var context = TestDatabase.CreateMcpContext();
        context.Model.FindEntityType(typeof(OwnerAccount)).ShouldBeNull();
        context.Model.FindEntityType(typeof(SignInEvent)).ShouldBeNull();
    }

    private static void CascadesToOwner(IEntityType entity)
    {
        var key = entity.GetForeignKeys().ShouldHaveSingleItem();
        key.PrincipalEntityType.ClrType.ShouldBe(typeof(OwnerAccount));
        key.DeleteBehavior.ShouldBe(DeleteBehavior.Cascade);
    }

    private static List<string> Checks(IEntityType entity) => entity.GetCheckConstraints().Select(check => check.Name!).ToList();

    private static List<string> Indexes(IEntityType entity) => entity.GetIndexes().Select(index => index.GetDatabaseName()!).ToList();

    private static IEntityType Entity<T>()
    {
        using var context = TestDatabase.CreateAuthContext();
        return context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(T)).ShouldNotBeNull();
    }

    private static (string Name, string Type, bool Nullable) Column(IEntityType entity, string property, StoreObjectIdentifier table)
    {
        var column = entity.FindProperty(property).ShouldNotBeNull();
        return (column.GetColumnName(table)!, column.GetColumnType(), column.IsColumnNullable(table));
    }
}
