// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Retention;

/// <summary>Maps <see cref="OwnerConversationRetention"/> to <c>owner_conversation_retention</c>.</summary>
internal static class ConversationRetentionModelConfiguration
{
    internal static void Apply(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<OwnerConversationRetention>(entity =>
        {
            entity.ToTable(ConversationRetentionTables.Retention);
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).ValueGeneratedNever();
        });
}
