// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Demo.Api.DemoSignIn;

/// <summary>The database of the demo's linked instance, created at start (no migrations).</summary>
/// <param name="options">Npgsql with snake_case names</param>
public sealed class DemoSignInLinkedDbContext(DbContextOptions<DemoSignInLinkedDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(
            CogiArtCommonAreas.Auth | CogiArtCommonAreas.Llm | CogiArtCommonAreas.AppLinkLinked | CogiArtCommonAreas.SignInLinked
            | CogiArtCommonAreas.WithoutSpeech);
}
