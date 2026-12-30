// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Notices;

/// <summary>A source whose owner may confirm with a passkey and keeps the owner notices of the library.</summary>
/// <param name="options">Npgsql with snake_case names</param>
internal sealed class OwnerNoticeSourceLogTestDbContext(DbContextOptions<OwnerNoticeSourceLogTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(
            CogiArtCommonAreas.Auth | CogiArtCommonAreas.Passkeys | CogiArtCommonAreas.Llm | CogiArtCommonAreas.AppLinkSource
            | CogiArtCommonAreas.OwnerNotices | CogiArtCommonAreas.WithoutSpeech);
}
