// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The database of the integration tests: <c>cogiart_common_test</c> only (any other name is refused, so a test never empties a real
/// database). It is created from the full library model (<see cref="FullTestDbContext"/>) once per run and emptied before each test.
/// The first use of <see cref="ConnectionString"/> takes <see cref="TestDatabaseRunLock"/>, so two runs never share the database.
/// </summary>
internal static class TestDatabase
{
    internal const string DatabaseName = "cogiart_common_test";
    private const string ConnectionVariable = "COGIART_COMMON_TEST_DB";
    private const string LocalDefault = "Host=localhost;Port=5434;Database=cogiart_common_test;Username=postgres;Password=admin";
    private const string DatabaseKey = "Database";

    private static readonly SemaphoreSlim CreateLock = new(1, 1);
    private static bool _created;

    /// <summary>The configured server, without the run lock: for tests that only use databases of their own on it.</summary>
    internal static string Configured => Environment.GetEnvironmentVariable(ConnectionVariable) ?? LocalDefault;

    internal static string ConnectionString
    {
        get
        {
            var connectionString = Require(Configured);
            TestDatabaseRunLock.Acquire(connectionString);
            return connectionString;
        }
    }

    internal static string Require(string connectionString)
    {
        var builder = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = connectionString };
        var name = builder.TryGetValue(DatabaseKey, out var value) ? value?.ToString() : null;
        return name == DatabaseName
            ? connectionString
            : throw new InvalidOperationException($"Integration tests only run against the database {DatabaseName}.");
    }

    internal static DbContextOptions<TestDbContext> Options() =>
        new DbContextOptionsBuilder<TestDbContext>().UseNpgsql(ConnectionString).UseSnakeCaseNamingConvention().Options;

    internal static TestDbContext CreateContext() => new(Options());

    internal static DbContextOptions<McpTestDbContext> McpOptions() =>
        new DbContextOptionsBuilder<McpTestDbContext>().UseNpgsql(ConnectionString).UseSnakeCaseNamingConvention().Options;

    internal static McpTestDbContext CreateMcpContext() => new(McpOptions());

    internal static DbContextOptions<AuthTestDbContext> AuthOptions() =>
        new DbContextOptionsBuilder<AuthTestDbContext>().UseNpgsql(ConnectionString).UseSnakeCaseNamingConvention().Options;

    internal static AuthTestDbContext CreateAuthContext() => new(AuthOptions());

    internal static DbContextOptions<DevicesTestDbContext> DevicesOptions() =>
        new DbContextOptionsBuilder<DevicesTestDbContext>().UseNpgsql(ConnectionString).UseSnakeCaseNamingConvention().Options;

    internal static DevicesTestDbContext CreateDevicesContext() => new(DevicesOptions());

    internal static DbContextOptions<McpClientTestDbContext> McpClientOptions() =>
        new DbContextOptionsBuilder<McpClientTestDbContext>().UseNpgsql(ConnectionString).UseSnakeCaseNamingConvention().Options;

    internal static McpClientTestDbContext CreateMcpClientContext() => new(McpClientOptions());

    internal static AppLinkSourceTestDbContext CreateAppLinkSourceContext() => new(
        new DbContextOptionsBuilder<AppLinkSourceTestDbContext>().UseNpgsql(ConnectionString).UseSnakeCaseNamingConvention().Options);

    internal static async Task ResetAsync()
    {
        await using var context = new FullTestDbContext(
            new DbContextOptionsBuilder<FullTestDbContext>().UseNpgsql(ConnectionString).UseSnakeCaseNamingConvention().Options);
        await CreateLock.WaitAsync();
        try
        {
            if (!_created)
            {
                await context.Database.EnsureDeletedAsync();
                await context.Database.EnsureCreatedAsync();
                _created = true;
            }
        }
        finally
        {
            CreateLock.Release();
        }

        await context.Database.ExecuteSqlRawAsync("TRUNCATE owner_preference, speech_setting, speech_glossary_entry, llm_task_model, llm_model_setting, llm_provider_setting, llm_model_sync_log, llm_daily_usage, mcp_access_token, mcp_app_token_event, owner_account, owner_session, owner_recovery_code, auth_throttle, sign_in_event, paired_device, device_event, device_audit_key, mcp_client_call, mcp_client_tool, mcp_client_connection, mcp_client_audit_key, mcp_client_app_refusal, app_link_client, app_link_source, app_link_shared_section, app_sign_in_approval, app_sign_in_sign_out, app_sign_in_session, app_sign_in_link_mark, app_sign_in_sign_off, app_sign_in_own_sign_out, emergency_link, owner_profile_setting, owner_notice, owner_passkey, owner_about_me, owner_about_me_app, owner_conversation_retention");
    }
}
