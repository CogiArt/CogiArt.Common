// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>A source app with its own sign-in: the connected apps and the yeses of the shared sign-in.</summary>
/// <param name="options">Npgsql with snake_case names</param>
public sealed class SignInSourceTestDbContext(DbContextOptions<SignInSourceTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.AppLinkSource | CogiArtCommonAreas.SignInSource);
}
