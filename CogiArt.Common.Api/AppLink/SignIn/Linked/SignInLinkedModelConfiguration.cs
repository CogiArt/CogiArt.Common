// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.Auth.Sessions;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>Maps the linked side's tables; needs the Auth tables. A derived mark goes with its session row.</summary>
internal static class SignInLinkedModelConfiguration
{
    private const string EmergencyLinkHashIndexName = "ix_emergency_link_value_hash";

    internal static void Apply(ModelBuilder modelBuilder, bool librarySessions = true)
    {
        modelBuilder.Entity<SignInDerivedSession>(entity =>
        {
            entity.ToTable(SignInTables.Session);
            entity.HasKey(row => row.SessionId);
            entity.Property(row => row.SessionId).ValueGeneratedNever();
            entity.Property(row => row.Kind).HasConversion<string>().HasMaxLength(SignInKinds.MaxLength);
            if (librarySessions)
            {
                entity.HasOne<OwnerSession>().WithOne().HasForeignKey<SignInDerivedSession>(row => row.SessionId)
                    .OnDelete(DeleteBehavior.Cascade);
            }
        });
        modelBuilder.Entity<SignInLinkMark>(entity =>
        {
            entity.ToTable(SignInTables.LinkMark);
            entity.Property(row => row.Id).ValueGeneratedNever();
        });
        modelBuilder.Entity<SignInPendingSignOff>(entity =>
        {
            entity.ToTable(SignInTables.PendingSignOff);
            entity.Property(row => row.Id).ValueGeneratedNever();
            entity.Property(row => row.Kind).HasConversion<string>().HasMaxLength(SignInKinds.MaxLength);
        });
        if (librarySessions)
        {
            modelBuilder.Entity<EmergencyLink>(entity =>
            {
                entity.ToTable(SignInTables.EmergencyLink);
                entity.Property(row => row.Id).ValueGeneratedNever();
                entity.HasIndex(row => row.ValueHash).IsUnique().HasDatabaseName(EmergencyLinkHashIndexName);
            });
        }
    }
}
