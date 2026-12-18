// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Common.Api.Tests.Integration;

/// <summary>
/// Every table of the library (preferences, speech, LLM, MCP, Auth, Devices and McpClient). The test database is created from it, so every narrower
/// test context finds its tables in it.
/// </summary>
/// <param name="options">Npgsql with snake_case names</param>
public sealed class FullTestDbContext(DbContextOptions<FullTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyKlacksCommonConfigurations(
            KlacksCommonAreas.Llm | KlacksCommonAreas.Mcp | KlacksCommonAreas.Auth | KlacksCommonAreas.Devices | KlacksCommonAreas.McpClient);
}
