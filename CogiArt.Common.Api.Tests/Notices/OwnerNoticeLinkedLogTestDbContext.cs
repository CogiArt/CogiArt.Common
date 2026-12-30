// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Notices;

/// <summary>A linked app with the library's Auth area that keeps the owner notices of the library.</summary>
/// <param name="options">Npgsql with snake_case names</param>
internal sealed class OwnerNoticeLinkedLogTestDbContext(DbContextOptions<OwnerNoticeLinkedLogTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(
            CogiArtCommonAreas.Auth | CogiArtCommonAreas.Llm | CogiArtCommonAreas.AppLinkLinked | CogiArtCommonAreas.OwnerNotices
            | CogiArtCommonAreas.WithoutSpeech);
}
