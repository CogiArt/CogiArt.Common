// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.McpClient;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NpgsqlTypes;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Whether this program opens the secrets the library's areas stored: a changed purpose or application name leaves every key of the ring
/// readable and still opens none of them. Each purpose is looked at on its own and one secret that opens is enough, so one that was lost
/// earlier does not stop a new release. An ended link and, while the house signs the owner in, an own authenticator are not used and do
/// not count. The database may be one an older release left: a missing table or column holds nothing. Everything
/// is read on a connection of its own that cannot write; no secret leaves this class.
/// </summary>
internal static class KcStoredSecretCheck
{
    private const int ConnectSeconds = 15;
    private const int CommandSeconds = 30;
    private const string ReadOnlySql = "SET default_transaction_read_only = on; SET row_security = off";

    internal static readonly IReadOnlyList<KcStoredSecretColumn> Columns =
    [
        new(LlmTables.ProviderSetting, "protected_api_key", options => options.Llm.SecretPurpose),
        new(AuthTables.OwnerAccount, "protected_totp_secret", options => options.Auth.SignInAtHouse ? string.Empty : options.Auth.SecretPurpose),
        new(McpClientTables.Connection, "token_protected", options => options.McpClient.SecretPurpose),
        new(AppLinkTables.Source, "protected_token", options => options.AppLink.SecretPurpose),
        new(AppLinkTables.Source, "protected_link_key", options => options.AppLink.SecretPurpose),
        new(AppLinkTables.Client, "protected_link_key", options => options.AppLink.SecretPurpose, nameof(AppLinkClientState.Revoked)),
    ];

    /// <param name="services">The app's services (Data Protection)</param>
    /// <param name="options">The app's options of the library (the purposes)</param>
    /// <param name="connectionString">The app's database</param>
    /// <returns>True when every purpose with stored secrets opens one, false when one opens none, null when the database could not be asked</returns>
    internal static async Task<bool?> OpensAsync(IServiceProvider services, CogiArtCommonOptions options, string? connectionString)
    {
        var purposes = Columns.GroupBy(column => column.Purpose(options), StringComparer.Ordinal)
            .Where(group => !string.IsNullOrWhiteSpace(group.Key)).ToList();
        if (purposes.Count == 0)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return null;
        }

        try
        {
            await using var connection = await OpenAsync(connectionString);
            foreach (var purpose in purposes)
            {
                var secrets = new List<string>();
                foreach (var column in purpose)
                {
                    secrets.AddRange(await ReadAsync(connection, column));
                }

                var protector = services.GetRequiredService<IDataProtectionProvider>().CreateProtector(purpose.Key);
                if (secrets.Count > 0 && !secrets.Any(secret => Opens(protector, secret)))
                {
                    return false;
                }
            }

            return true;
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.InvalidCatalogName)
        {
            return true;
        }
        catch (Exception exception) when (exception is NpgsqlException or ArgumentException or TimeoutException)
        {
            return null;
        }
    }

    private static async Task<NpgsqlConnection> OpenAsync(string connectionString)
    {
        var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(connectionString)
        {
            Pooling = false, Timeout = ConnectSeconds, CommandTimeout = CommandSeconds,
        }.ConnectionString);
        try
        {
            await connection.OpenAsync();
            await using var readOnly = new NpgsqlCommand(ReadOnlySql, connection);
            await readOnly.ExecuteNonQueryAsync();
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private static async Task<IReadOnlyList<string>> ReadAsync(NpgsqlConnection connection, KcStoredSecretColumn column)
    {
        var secrets = new List<string>();
        try
        {
            // Through the row as JSON a missing column "state" reads as null, so its row counts instead of the whole table being passed over.
            await using var command = new NpgsqlCommand(
                $"SELECT {column.Name} FROM {column.Table} t WHERE {column.Name} <> '' AND ($1 IS NULL OR to_jsonb(t) ->> 'state' IS DISTINCT FROM $1)",
                connection);
            command.Parameters.Add(new NpgsqlParameter<string?> { TypedValue = column.EndedState, NpgsqlDbType = NpgsqlDbType.Text });
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                secrets.Add(reader.GetString(0));
            }
        }
        catch (PostgresException exception) when (exception.SqlState is PostgresErrorCodes.UndefinedTable or PostgresErrorCodes.UndefinedColumn)
        {
            return [];
        }

        return secrets;
    }

    /// <summary>The areas store the protected bytes as base64 or as base64url without padding.</summary>
    private static bool Opens(IDataProtector protector, string secret)
    {
        try
        {
            protector.Unprotect(WebEncoders.Base64UrlDecode(secret.TrimEnd('=').Replace('+', '-').Replace('/', '_')));
            return true;
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException or InvalidOperationException)
        {
            return false;
        }
    }
}
