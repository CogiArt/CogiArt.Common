// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.OwnerNotices;

/// <summary>Maps <see cref="OwnerNotice"/> to <c>owner_notice</c>.</summary>
internal static class OwnerNoticeModelConfiguration
{
    private const string Table = "owner_notice";

    internal static void Apply(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<OwnerNotice>(entity =>
        {
            entity.ToTable(Table);
            entity.HasKey(notice => notice.Id);
            entity.Property(notice => notice.Id).ValueGeneratedNever();
            entity.Property(notice => notice.Name).HasMaxLength(OwnerNotice.NameLength);
        });
}
