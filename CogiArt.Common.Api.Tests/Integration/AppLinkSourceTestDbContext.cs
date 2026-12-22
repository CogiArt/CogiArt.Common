// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>A source app without the Auth, LLM and speech areas: preferences and the table of connected apps only.</summary>
internal sealed class AppLinkSourceTestDbContext(DbContextOptions<AppLinkSourceTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.AppLinkSource | CogiArtCommonAreas.WithoutSpeech);
}
