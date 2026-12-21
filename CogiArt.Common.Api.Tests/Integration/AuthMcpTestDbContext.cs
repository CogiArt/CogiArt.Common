// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>A model with the preference, MCP and Auth tables (speech and LLM off), the model of the Auth host with the MCP area on.</summary>
/// <param name="options">Npgsql with snake_case names</param>
public sealed class AuthMcpTestDbContext(DbContextOptions<AuthMcpTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.WithoutSpeech | CogiArtCommonAreas.Mcp | CogiArtCommonAreas.Auth);
}