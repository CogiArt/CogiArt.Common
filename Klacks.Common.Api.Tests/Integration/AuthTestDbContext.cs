// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Common.Api.Tests.Integration;

/// <summary>
/// The full test model (preferences, speech, LLM, MCP and Auth). The test database is created from it, so the narrower test contexts
/// find their tables in it too; the Auth tests read and write through it.
/// </summary>
/// <param name="options">Npgsql with snake_case names</param>
public sealed class AuthTestDbContext(DbContextOptions<AuthTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyKlacksCommonConfigurations(KlacksCommonAreas.Llm | KlacksCommonAreas.Mcp | KlacksCommonAreas.Auth);
}
