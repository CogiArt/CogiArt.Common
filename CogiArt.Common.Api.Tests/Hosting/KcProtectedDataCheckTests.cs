// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary><see cref="KcProtectedDataCheck"/> against databases of its own, built by hand so that they need not match today's model.</summary>
[TestFixture]
public class KcProtectedDataCheckTests
{
    private const string Owner = "CREATE TABLE owner_account (id int)";
    private const string Link = "CREATE TABLE app_link_source (id int, protected_link_key text)";
    private const string LinkRow = "INSERT INTO app_link_source VALUES (1, 'cipher')";
    private const string ClosedPort = "Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x";

    [Test]
    public async Task A_missing_database_is_none_and_stays_missing()
    {
        var name = ThrowawayDatabase.NewName();

        (await KcProtectedDataCheck.FindAsync(ThrowawayDatabase.On(name))).ShouldBe(KcProtectedData.None);

        (await ThrowawayDatabase.ExistsAsync(name)).ShouldBeFalse();
    }

    [Test]
    public Task A_database_without_tables_is_none() => ShouldBeAsync(KcProtectedData.None);

    [Test]
    public Task Tables_without_an_owner_or_a_protected_value_are_none() => ShouldBeAsync(
        KcProtectedData.None, Owner, Link, "INSERT INTO app_link_source VALUES (1, NULL), (2, '')",
        "CREATE TABLE raw (protected_key bytea)", "INSERT INTO raw VALUES (NULL), ('')",
        "CREATE TABLE document (password_protected boolean, protected_utc timestamptz)", "INSERT INTO document VALUES (true, now())");

    [Test]
    public Task An_owner_row_is_present() => ShouldBeAsync(KcProtectedData.Present, Owner, "INSERT INTO owner_account VALUES (1)");

    [Test]
    public Task A_protected_link_key_without_an_owner_row_is_present() => ShouldBeAsync(KcProtectedData.Present, Owner, Link, LinkRow);

    [TestCase("CREATE TABLE old (token_protected varchar(50))", "INSERT INTO old VALUES ('x')")]
    [TestCase("CREATE TABLE old (protected_key bytea)", "INSERT INTO old VALUES ('\\x01')")]
    [TestCase("CREATE TABLE \"Old Rows\" (\"ProtectedKey\" text)", "INSERT INTO \"Old Rows\" VALUES ('x')")]
    [TestCase("CREATE SCHEMA app", "CREATE TABLE app.old (protected_key text)", "INSERT INTO app.old VALUES ('x')")]
    [TestCase("CREATE DOMAIN cipher AS bytea", "CREATE TABLE old (protected_key cipher)", "INSERT INTO old VALUES ('\\x01')")]
    [TestCase("CREATE TABLE old (id int, protected_key text) PARTITION BY LIST (id)",
        "CREATE TABLE old_1 PARTITION OF old FOR VALUES IN (1)", "INSERT INTO old VALUES (1, 'x')")]
    public Task Any_text_or_binary_column_named_protected_counts(params string[] statements) =>
        ShouldBeAsync(KcProtectedData.Present, statements);

    [Test]
    public async Task A_table_the_app_may_not_read_is_unknown_also_beside_a_readable_value()
    {
        await using var database = await ThrowawayDatabase.CreateAsync(Owner, Link, LinkRow);
        var connection = await database.AsRoleAsync("GRANT SELECT ON app_link_source TO {role}");

        (await KcProtectedDataCheck.FindAsync(connection)).ShouldBe(KcProtectedData.Unknown);

        await database.ExecuteAsync("DROP TABLE owner_account");
        (await KcProtectedDataCheck.FindAsync(connection)).ShouldBe(KcProtectedData.Present);
    }

    [Test]
    public async Task Rows_hidden_by_row_security_are_unknown()
    {
        await using var database = await ThrowawayDatabase.CreateAsync(Link, LinkRow, "ALTER TABLE app_link_source ENABLE ROW LEVEL SECURITY");
        var connection = await database.AsRoleAsync("GRANT SELECT ON app_link_source TO {role}");

        (await KcProtectedDataCheck.FindAsync(connection)).ShouldBe(KcProtectedData.Unknown);
    }

    [TestCase(ClosedPort)]
    [TestCase(null)]
    [TestCase(" ")]
    [TestCase("not a connection string")]
    public async Task A_database_that_cannot_be_asked_is_unknown(string? connectionString) =>
        (await KcProtectedDataCheck.FindAsync(connectionString)).ShouldBe(KcProtectedData.Unknown);

    [Test]
    public async Task A_cancelled_check_gives_no_answer() =>
        await Should.ThrowAsync<OperationCanceledException>(() => KcProtectedDataCheck.FindAsync(ClosedPort, new CancellationToken(canceled: true)));

    [Test]
    public void Every_protected_property_of_the_library_is_a_column_the_check_finds()
    {
        using var context = new FullTestDbContext(
            new DbContextOptionsBuilder<FullTestDbContext>().UseNpgsql(ClosedPort).UseSnakeCaseNamingConvention().Options);
        var columns = context.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties())
            .Where(property => property.Name.Contains("Protected", StringComparison.Ordinal) && property.ClrType != typeof(bool))
            .ToList();

        columns.ShouldNotBeEmpty();
        columns.ShouldAllBe(property => property.GetColumnName().Contains("protected"));
        columns.Select(property => property.GetColumnType().Split('(')[0]).Distinct()
            .ShouldBeSubsetOf(["text", "character varying", "bytea"]);
    }

    private static async Task ShouldBeAsync(KcProtectedData expected, params string[] statements)
    {
        await using var database = await ThrowawayDatabase.CreateAsync(statements);
        var before = await database.ContentAsync();

        (await KcProtectedDataCheck.FindAsync(database.ConnectionString)).ShouldBe(expected);

        (await database.ContentAsync()).ShouldBe(before);
    }
}
