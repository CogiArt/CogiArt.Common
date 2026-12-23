// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Demo.Api.DemoSignIn;

/// <summary>The database of the demo's source instance, created at start (no migrations).</summary>
/// <param name="options">Npgsql with snake_case names</param>
public sealed class DemoSignInSourceDbContext(DbContextOptions<DemoSignInSourceDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(
            CogiArtCommonAreas.Auth | CogiArtCommonAreas.AppLinkSource | CogiArtCommonAreas.SignInSource
            | CogiArtCommonAreas.WithoutSpeech);
}
