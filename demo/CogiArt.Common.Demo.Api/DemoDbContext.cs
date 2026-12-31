// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Demo.Api;

/// <summary>
/// The demo's database context: it holds no table of its own and takes the library's tables, like an including app does.
/// </summary>
/// <param name="options">Npgsql with snake_case names (set in Program.cs and in <see cref="DemoDbContextFactory"/>)</param>
public sealed class DemoDbContext(DbContextOptions<DemoDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.Llm | CogiArtCommonAreas.Mcp | CogiArtCommonAreas.Auth | CogiArtCommonAreas.Devices | CogiArtCommonAreas.McpClient | CogiArtCommonAreas.LlmDailyUsage);
}