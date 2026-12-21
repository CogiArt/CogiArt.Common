// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// A context like the one of an app that uses only the colour scheme and the UI language: it takes the library's configurations
/// without the speech and without the LLM area.
/// </summary>
/// <param name="options">Npgsql with snake_case names</param>
public sealed class PreferencesOnlyTestDbContext(DbContextOptions<PreferencesOnlyTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.WithoutSpeech);
}
