// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Common.Api.Tests.Integration;

/// <summary>
/// The model of an app with the MCP area and without speech and LLM: what the MCP web hosts of the tests run on (same test database).
/// </summary>
public sealed class McpOnlyTestDbContext(DbContextOptions<McpOnlyTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyKlacksCommonConfigurations(KlacksCommonAreas.WithoutSpeech | KlacksCommonAreas.Mcp);
}
