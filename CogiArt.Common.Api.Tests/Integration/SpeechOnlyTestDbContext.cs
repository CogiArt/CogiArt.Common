// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// A context like the one of an app that uses only the preferences and the speech area: it takes the library's configurations
/// without the LLM area. It is never created in a database itself; a speech-only host reads its tables from the test database, which
/// <see cref="TestDbContext"/> creates.
/// </summary>
/// <param name="options">Npgsql with snake_case names</param>
public sealed class SpeechOnlyTestDbContext(DbContextOptions<SpeechOnlyTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ApplyCogiArtCommonConfigurations();
}
