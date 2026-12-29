// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>A source app that keeps the conversation retention: preferences, the table of connected apps and the setting.</summary>
internal sealed class ConversationRetentionSourceTestDbContext(DbContextOptions<ConversationRetentionSourceTestDbContext> options)
    : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(
            CogiArtCommonAreas.AppLinkSource | CogiArtCommonAreas.ConversationRetention | CogiArtCommonAreas.WithoutSpeech);
}
