// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>A linked app that has the speech area.</summary>
internal sealed class AppLinkSpeechLinkedTestDbContext(DbContextOptions<AppLinkSpeechLinkedTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.Llm | CogiArtCommonAreas.AppLinkLinked | CogiArtCommonAreas.Profile);
}
