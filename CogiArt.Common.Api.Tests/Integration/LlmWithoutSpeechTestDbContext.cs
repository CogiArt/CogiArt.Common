// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// A context like the one of a headless app that uses the LLM area but no speech: preferences and LLM tables, no speech table.
/// </summary>
/// <param name="options">Npgsql with snake_case names</param>
public sealed class LlmWithoutSpeechTestDbContext(DbContextOptions<LlmWithoutSpeechTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.Llm | CogiArtCommonAreas.WithoutSpeech);
}
