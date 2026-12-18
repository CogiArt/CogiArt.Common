// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Common.Api.Tests.Integration;

/// <summary>
/// The full test model (preferences, speech, LLM and MCP). The test database is created from it, so the narrower test contexts find
/// their tables in it too; the MCP tests read and write through it.
/// </summary>
public sealed class McpTestDbContext(DbContextOptions<McpTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyKlacksCommonConfigurations(KlacksCommonAreas.Llm | KlacksCommonAreas.Mcp);
}
