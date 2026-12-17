// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Common.Api.Tests.Integration;

/// <summary>
/// A context like the one of an app that uses only the preferences and the speech area: it takes the library's configurations
/// without the LLM area. Only its model is read; it is never created in a database.
/// </summary>
/// <param name="options">Npgsql with snake_case names</param>
public sealed class SpeechOnlyTestDbContext(DbContextOptions<SpeechOnlyTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ApplyKlacksCommonConfigurations();
}
