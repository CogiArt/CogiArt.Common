// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>Maps the source's tables: one yes per link and attempt.</summary>
internal static class SignInSourceModelConfiguration
{
    internal static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SignInApproval>(entity =>
        {
            entity.ToTable(SignInTables.Approval);
            entity.Property(approval => approval.Id).ValueGeneratedNever();
            entity.Property(approval => approval.Restricted).HasDefaultValue(false);
            entity.Property(approval => approval.Kind).HasConversion<string>().HasMaxLength(SignInKinds.MaxLength);
            entity.HasIndex(approval => new { approval.LinkId, approval.AttemptId }).IsUnique();
            entity.HasIndex(approval => approval.ReferenceHash);
        });
        modelBuilder.Entity<SignInSignOutMark>(entity =>
        {
            entity.ToTable(SignInTables.SignOutMark);
            entity.Property(mark => mark.Id).ValueGeneratedNever();
        });
    }
}
