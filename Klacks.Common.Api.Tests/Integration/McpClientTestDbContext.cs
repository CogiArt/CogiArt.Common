// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Common.Api.Tests.Integration;

/// <summary>
/// The model of the McpClient test hosts: preferences, Auth and McpClient (speech off, no MCP server, Devices or LLM tables), so the
/// area is proven to need nothing but Auth.
/// </summary>
/// <param name="options">Npgsql with snake_case names</param>
public sealed class McpClientTestDbContext(DbContextOptions<McpClientTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyKlacksCommonConfigurations(
            KlacksCommonAreas.WithoutSpeech | KlacksCommonAreas.Auth | KlacksCommonAreas.McpClient);
}
