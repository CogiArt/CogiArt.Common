// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.Throttle;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Auth;

/// <summary>
/// Maps the Auth area to the reference app's tables: the single owner row, the sessions and recovery codes (removed with the owner), the
/// brake counters (keyed by their name) and the sign-in log (no foreign key, so it outlives sessions and a reset).
/// </summary>
internal static class AuthModelConfiguration
{
    private const string FixedHashType = "character(64)";

    internal static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OwnerAccount>(entity =>
        {
            entity.ToTable(AuthTables.OwnerAccount, table =>
            {
                table.HasCheckConstraint(AuthTables.OwnerSingleRowName, AuthTables.OwnerSingleRow);
                table.HasCheckConstraint(AuthTables.OwnerTotpName, AuthTables.OwnerTotp);
            });
            entity.Property(owner => owner.Id).ValueGeneratedNever();
            entity.Property(owner => owner.SignInAtHouse).HasDefaultValue(false);
            entity.Property(owner => owner.CredentialVersion).HasDefaultValueSql(AuthTables.OwnerCredentialVersionDefault);
            entity.Ignore(owner => owner.HasTotp);
        });

        modelBuilder.Entity<OwnerRecoveryCode>(entity =>
        {
            entity.ToTable(AuthTables.RecoveryCode);
            entity.Property(code => code.Id).ValueGeneratedNever();
            entity.HasIndex(code => code.OwnerId).HasDatabaseName(AuthTables.RecoveryCodeOwnerIndexName);
            entity.HasOne<OwnerAccount>().WithMany().HasForeignKey(code => code.OwnerId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OwnerSession>(entity =>
        {
            entity.ToTable(AuthTables.OwnerSession, table =>
            {
                table.HasCheckConstraint(AuthTables.SessionAuthMethodName, AuthTables.SessionAuthMethod);
                table.HasCheckConstraint(AuthTables.SessionDevicePlatformName, AuthTables.DevicePlatform);
                table.HasCheckConstraint(AuthTables.SessionDeviceBrowserName, AuthTables.DeviceBrowser);
                table.HasCheckConstraint(AuthTables.SessionExpiryName, AuthTables.SessionExpiry);
                table.HasCheckConstraint(AuthTables.SessionTokenHashName, AuthTables.SessionTokenHash);
            });
            entity.Property(session => session.Id).ValueGeneratedNever();
            entity.Property(session => session.TokenHash).HasColumnType(FixedHashType);
            entity.HasIndex(session => session.TokenHash).IsUnique().HasDatabaseName(AuthTables.SessionTokenHashIndexName);
            entity.HasIndex(session => session.OwnerId).HasDatabaseName(AuthTables.SessionOwnerIndexName);
            entity.HasOne<OwnerAccount>().WithMany().HasForeignKey(session => session.OwnerId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuthThrottleEntry>(entity =>
        {
            entity.ToTable(AuthTables.Throttle, table => table.HasCheckConstraint(AuthTables.ThrottleCountsName, AuthTables.ThrottleCounts));
            entity.HasKey(entry => entry.Key);
        });

        modelBuilder.Entity<SignInEvent>(entity =>
        {
            entity.ToTable(AuthTables.SignInEvent, table =>
            {
                table.HasCheckConstraint(AuthTables.EventKindName, AuthTables.EventKind);
                table.HasCheckConstraint(AuthTables.EventOutcomeName, AuthTables.EventOutcome);
                table.HasCheckConstraint(AuthTables.EventMethodName, AuthTables.EventMethod);
                table.HasCheckConstraint(AuthTables.EventDevicePlatformName, AuthTables.DevicePlatform);
                table.HasCheckConstraint(AuthTables.EventDeviceBrowserName, AuthTables.DeviceBrowser);
            });
            entity.Property(entry => entry.Id).ValueGeneratedNever();
            entity.HasIndex(entry => entry.OccurredUtc).HasDatabaseName(AuthTables.EventOccurredIndexName);
        });
    }
}