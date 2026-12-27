// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>A source app with the about-me area: preferences, the table of connected apps and the owner's details.</summary>
internal sealed class AboutMeSourceTestDbContext(DbContextOptions<AboutMeSourceTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(
            CogiArtCommonAreas.AppLinkSource | CogiArtCommonAreas.AboutMe | CogiArtCommonAreas.WithoutSpeech);
}
