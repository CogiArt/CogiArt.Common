// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Tests.Architecture;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Retention.Sample;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Retention;

/// <summary>The store of the README is the one tested here: it works, and the README shows it letter for letter.</summary>
[TestFixture]
[NonParallelizable]
public class ConversationRetentionSampleStoreTests
{
    private const string DropTable = "DROP TABLE IF EXISTS kept_conversation_retention";

    [Test]
    public async Task The_sample_store_keeps_and_changes_its_one_row()
    {
        await TestDatabase.ResetAsync();
        await using var context = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(TestDatabase.ConnectionString).Options);
        await context.Database.ExecuteSqlRawAsync(DropTable);
        await context.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
        try
        {
            var store = new AppKeptConversationRetention(context);
            (await store.ReadAsync(CancellationToken.None)).ShouldBeNull();

            await store.ChangeAsync(kept => kept is null ? [1] : null, CancellationToken.None);
            await store.ChangeAsync(_ => null, CancellationToken.None);
            (await store.ReadAsync(CancellationToken.None)).ShouldBe(new byte[] { 1 });

            await store.ChangeAsync(kept => [.. kept!, 2], CancellationToken.None);
            (await store.ReadAsync(CancellationToken.None)).ShouldBe(new byte[] { 1, 2 });
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync(DropTable);
        }
    }

    [TestCase("KeptRetention")]
    [TestCase("KeptRetentionConfiguration")]
    [TestCase("AppKeptConversationRetention")]
    public void The_readme_shows_the_tested_code(string type)
    {
        var root = RepositoryPaths.RepositoryRoot();
        var source = Text(Path.Combine(root, "CogiArt.Common.Api.Tests", "Retention", "Sample", type + ".cs"));

        Text(Path.Combine(root, "README.md")).ShouldContain(source[source.IndexOf("public sealed class", StringComparison.Ordinal)..].Trim());
    }

    private static string Text(string path) => File.ReadAllText(path).ReplaceLineEndings("\n");
}
