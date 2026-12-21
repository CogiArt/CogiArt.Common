// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// A model with the preference and the Auth tables only (speech off), the model of the Auth test hosts.
/// </summary>
/// <param name="options">Npgsql with snake_case names</param>
public sealed class AuthOnlyTestDbContext(DbContextOptions<AuthOnlyTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.WithoutSpeech | CogiArtCommonAreas.Auth);
}