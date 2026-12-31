// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// Every table of the library (preferences, speech, LLM, MCP, Auth, Devices, McpClient and AppLink). The test database is created from it, so every narrower
/// test context finds its tables in it.
/// </summary>
/// <param name="options">Npgsql with snake_case names</param>
public sealed class FullTestDbContext(DbContextOptions<FullTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(
            CogiArtCommonAreas.Llm | CogiArtCommonAreas.Mcp | CogiArtCommonAreas.Auth | CogiArtCommonAreas.Devices | CogiArtCommonAreas.McpClient
            | CogiArtCommonAreas.AppLinkSource | CogiArtCommonAreas.AppLinkLinked
            | CogiArtCommonAreas.SignInSource | CogiArtCommonAreas.SignInLinked | CogiArtCommonAreas.Profile
            | CogiArtCommonAreas.SignInOnly | CogiArtCommonAreas.OwnerNotices | CogiArtCommonAreas.Passkeys | CogiArtCommonAreas.AboutMe
            | CogiArtCommonAreas.ConversationRetention | CogiArtCommonAreas.LlmDailyUsage);
}
