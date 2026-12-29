// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Retention;

/// <summary>A house with its own sign-in, the retention setting and the owner notices of the library.</summary>
/// <param name="options">Npgsql with snake_case names</param>
internal sealed class ConversationRetentionProofTestDbContext(DbContextOptions<ConversationRetentionProofTestDbContext> options)
    : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.Auth | CogiArtCommonAreas.ConversationRetention
            | CogiArtCommonAreas.OwnerNotices | CogiArtCommonAreas.WithoutSpeech);
}
