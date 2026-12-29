// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CogiArt.Common.Api.Tests.Retention.Sample;

public sealed class KeptRetentionConfiguration : IEntityTypeConfiguration<KeptRetention>
{
    public void Configure(EntityTypeBuilder<KeptRetention> builder)
    {
        builder.ToTable("kept_conversation_retention");
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(row => row.Content).HasColumnName("content");
    }
}
