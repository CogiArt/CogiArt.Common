// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>The Auth area of an app that also keeps the owner notices of the library.</summary>
/// <param name="options">Npgsql with snake_case names</param>
internal sealed class OwnerNoticeAuthTestDbContext(DbContextOptions<OwnerNoticeAuthTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.Auth | CogiArtCommonAreas.OwnerNotices | CogiArtCommonAreas.WithoutSpeech);
}
