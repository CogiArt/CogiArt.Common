// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using Npgsql;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Whether a database holds something an app protected with its key ring, asked without the app's model, so it also answers for a
/// database that is not migrated yet or belongs to an older release. Present: the owner table has a row, or a text or bytea column
/// with "protected" in its name has a value that is neither null nor empty, in any schema but the system's. The columns come from
/// <c>pg_catalog</c>, which (unlike <c>information_schema</c>) also shows what the caller may not read; no value leaves the server.
/// Everything runs in one read-only transaction on a connection of its own. All places are asked in one statement, so one table the
/// caller may not read, or reads only in part because of row security, makes the whole answer <see cref="KcProtectedData.Unknown"/>.
/// </summary>
public static class KcProtectedDataCheck
{
    private const int ConnectSeconds = 15;
    private const int CommandSeconds = 30;
    private const string OwnerTableParameter = "owner_table";
    private const string ProbeSeparator = " OR ";
    private const string ReadOnlySql = "SET TRANSACTION READ ONLY; SET LOCAL row_security = off";

    private const string PlacesSql =
        """
        SELECT format('EXISTS (SELECT 1 FROM %I.%I)', n.nspname, c.relname)
        FROM pg_catalog.pg_class c
        JOIN pg_catalog.pg_namespace n ON n.oid = c.relnamespace
        WHERE c.relkind IN ('r', 'p', 'f') AND n.nspname !~ '^pg_' AND n.nspname <> 'information_schema' AND c.relname = @owner_table
        UNION ALL
        SELECT format('EXISTS (SELECT 1 FROM %I.%I WHERE octet_length(%I) > 0)', n.nspname, c.relname, a.attname)
        FROM pg_catalog.pg_class c
        JOIN pg_catalog.pg_namespace n ON n.oid = c.relnamespace
        JOIN pg_catalog.pg_attribute a ON a.attrelid = c.oid AND a.attnum > 0 AND NOT a.attisdropped
        JOIN pg_catalog.pg_type t ON t.oid = a.atttypid
        WHERE c.relkind IN ('r', 'p', 'f') AND n.nspname !~ '^pg_' AND n.nspname <> 'information_schema'
          AND a.attname ILIKE '%protected%'
          AND (t.typcategory = 'S' OR 'bytea'::regtype IN (t.oid, t.typbasetype))
        """;

    /// <param name="connectionString">The app's connection string; blank or malformed is <see cref="KcProtectedData.Unknown"/></param>
    /// <param name="cancellationToken">Ends the check with an <see cref="OperationCanceledException"/></param>
    public static async Task<KcProtectedData> FindAsync(string? connectionString, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return KcProtectedData.Unknown;
        }

        try
        {
            var settings = new NpgsqlConnectionStringBuilder(connectionString)
            {
                Pooling = false, Timeout = ConnectSeconds, CommandTimeout = CommandSeconds,
            };
            await using var connection = new NpgsqlConnection(settings.ConnectionString);
            await connection.OpenAsync(cancellationToken);
            return await AskAsync(connection, cancellationToken) ? KcProtectedData.Present : KcProtectedData.None;
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.InvalidCatalogName)
        {
            return KcProtectedData.None;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return KcProtectedData.Unknown;
        }
    }

    private static async Task<bool> AskAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var readOnly = new NpgsqlCommand(ReadOnlySql, connection, transaction))
        {
            await readOnly.ExecuteNonQueryAsync(cancellationToken);
        }

        var probes = new List<string>();
        await using (var places = new NpgsqlCommand(PlacesSql, connection, transaction))
        {
            places.Parameters.AddWithValue(OwnerTableParameter, AuthTables.OwnerAccount);
            await using var reader = await places.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                probes.Add(reader.GetString(0));
            }
        }

        if (probes.Count == 0)
        {
            return false;
        }

        await using var ask = new NpgsqlCommand($"SELECT {string.Join(ProbeSeparator, probes)}", connection, transaction);
        return await ask.ExecuteScalarAsync(cancellationToken) is true;
    }
}
