// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>An app that keeps the owner's notices in the library's table and has neither speech nor another area.</summary>
internal sealed class OwnerNoticesTestDbContext(DbContextOptions<OwnerNoticesTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.OwnerNotices | CogiArtCommonAreas.WithoutSpeech);
}
