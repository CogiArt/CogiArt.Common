// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Tests.Integration;
using Npgsql;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// A database of one test on the test server, with a random name, dropped at the end together with the login role a test asked for.
/// The shared test database and its run lock are not touched.
/// </summary>
internal sealed class ThrowawayDatabase : IAsyncDisposable
{
    private const string Maintenance = "postgres";
    private const string TablesSql =
        "SELECT format('%I.%I', schemaname, tablename) FROM pg_tables WHERE schemaname NOT IN ('pg_catalog', 'information_schema') ORDER BY 1";
    private const string ColumnsSql =
        "SELECT coalesce(string_agg(table_schema || '.' || table_name || '.' || column_name || ':' || data_type, ',' ORDER BY table_schema, table_name, ordinal_position), '') " +
        "FROM information_schema.columns WHERE table_schema NOT IN ('pg_catalog', 'information_schema')";

    private readonly string _name = NewName();
    private string? _role;

    internal string ConnectionString => On(_name);

    internal static string NewName() => $"kc_protected_{Guid.NewGuid():N}";

    internal static string On(string database) => new NpgsqlConnectionStringBuilder(TestDatabase.Configured)
    {
        Database = database, Pooling = false,
    }.ConnectionString;

    internal static async Task<ThrowawayDatabase> CreateAsync(params string[] statements)
    {
        var database = new ThrowawayDatabase();
        await ExecuteAsync(On(Maintenance), $"CREATE DATABASE {database._name}");
        try
        {
            foreach (var statement in statements)
            {
                await database.ExecuteAsync(statement);
            }
        }
        catch
        {
            await database.DisposeAsync();
            throw;
        }

        return database;
    }

    internal static async Task<bool> ExistsAsync(string name) =>
        await ScalarAsync(On(Maintenance), $"SELECT count(*) FROM pg_database WHERE datname = '{name}'") is not 0L;

    internal Task ExecuteAsync(string sql) => ExecuteAsync(ConnectionString, sql);

    /// <summary>A login role without any right on the tables; <c>{role}</c> in the statements is its name.</summary>
    internal async Task<string> AsRoleAsync(params string[] statements)
    {
        var password = Guid.NewGuid().ToString("N");
        var role = $"{_name}_role";
        await ExecuteAsync(On(Maintenance), $"CREATE ROLE {role} LOGIN PASSWORD '{password}'");
        _role = role;
        foreach (var statement in statements)
        {
            await ExecuteAsync(statement.Replace("{role}", role));
        }

        return new NpgsqlConnectionStringBuilder(ConnectionString) { Username = role, Password = password }.ConnectionString;
    }

    /// <summary>Every column and every row, to compare before and after.</summary>
    internal async Task<string> ContentAsync()
    {
        var content = new List<string> { (string)(await ScalarAsync(ConnectionString, ColumnsSql))! };
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        var tables = new List<string>();
        await using (var command = new NpgsqlCommand(TablesSql, connection))
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }
        }

        foreach (var table in tables)
        {
            content.Add(table + "=" + await ScalarAsync(ConnectionString, $"SELECT coalesce(string_agg(t::text, ';' ORDER BY t::text), '') FROM {table} t"));
        }

        return string.Join('\n', content);
    }

    public async ValueTask DisposeAsync()
    {
        await ExecuteAsync(On(Maintenance), $"DROP DATABASE IF EXISTS {_name} WITH (FORCE)");
        if (_role is not null)
        {
            await ExecuteAsync(On(Maintenance), $"DROP ROLE {_role}");
        }
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<object?> ScalarAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteScalarAsync();
    }
}
