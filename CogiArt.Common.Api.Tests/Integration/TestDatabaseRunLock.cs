// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Npgsql;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// Serialises test runs that share <c>cogiart_common_test</c>, also across clones and without <c>scripts/test.ps1</c>: before the first
/// use of the test database a run takes a session-level PostgreSQL advisory lock on <see cref="Key"/> in the maintenance database
/// <c>postgres</c> (the test database is dropped and created again, so it cannot hold the lock). The lock lives on its own unpooled
/// connection that stays open for the whole test process; PostgreSQL releases it when the process ends, also on a crash or a kill.
/// A run that finds the lock taken waits up to <see cref="MaxWait"/> (below the 5-minute hang timeout) and then fails naming the holder;
/// later uses in the same run fail at once with the same message instead of waiting again.
/// </summary>
/// <param name="testConnectionString">Connection string of the test database; host, port and user are reused for the maintenance database</param>
internal static class TestDatabaseRunLock
{
    internal const long Key = 0x4B43_5445_5354_4442;
    internal const string MaintenanceDatabase = "postgres";
    internal const string ApplicationNamePrefix = "kc-test";
    private const int ApplicationNameMaxLength = 63;
    private const int KeyHalfBits = 32;
    private const long LowHalfMask = 0xFFFF_FFFF;
    private const string SolutionPattern = "*.slnx";
    private const string TryLockSql = "SELECT pg_try_advisory_lock(@key)";
    private const string HolderSql =
        "SELECT a.application_name, a.pid, a.backend_start FROM pg_locks l JOIN pg_stat_activity a ON a.pid = l.pid " +
        "WHERE l.locktype = 'advisory' AND l.granted AND l.classid::bigint = @high AND l.objid::bigint = @low AND l.objsubid = 1";
    private const string UnknownHolder = "unknown holder";

    internal static readonly TimeSpan MaxWait = TimeSpan.FromMinutes(4);
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ReportInterval = TimeSpan.FromSeconds(30);

    private static readonly object Gate = new();
    private static NpgsqlConnection? _connection;
    private static string? _failure;

    internal static void Acquire(string testConnectionString)
    {
        lock (Gate)
        {
            if (_connection is not null)
            {
                return;
            }

            if (_failure is not null)
            {
                throw new InvalidOperationException(_failure);
            }

            var connection = new NpgsqlConnection(MaintenanceConnectionString(testConnectionString));
            connection.Open();
            try
            {
                WaitForLock(connection, MaxWait, PollInterval);
            }
            catch (InvalidOperationException exception)
            {
                connection.Dispose();
                _failure = exception.Message;
                throw;
            }
            catch
            {
                connection.Dispose();
                throw;
            }

            _connection = connection;
        }
    }

    internal static string MaintenanceConnectionString(string testConnectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(testConnectionString)
        {
            Database = MaintenanceDatabase,
            Pooling = false,
            ApplicationName = ApplicationName(),
        };
        return builder.ConnectionString;
    }

    internal static bool TryLock(NpgsqlConnection connection)
    {
        using var command = new NpgsqlCommand(TryLockSql, connection);
        command.Parameters.AddWithValue("key", Key);
        return command.ExecuteScalar() is true;
    }

    internal static string DescribeHolder(NpgsqlConnection connection)
    {
        using var command = new NpgsqlCommand(HolderSql, connection);
        command.Parameters.AddWithValue("high", Key >> KeyHalfBits);
        command.Parameters.AddWithValue("low", Key & LowHalfMask);
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? $"'{reader.GetString(0)}' (server pid {reader.GetInt32(1)}, since {reader.GetDateTime(2):O})"
            : UnknownHolder;
    }

    internal static void WaitForLock(NpgsqlConnection connection, TimeSpan maxWait, TimeSpan pollInterval)
    {
        var started = DateTime.UtcNow;
        var lastReport = DateTime.MinValue;
        while (!TryLock(connection))
        {
            var waited = DateTime.UtcNow - started;
            if (waited >= maxWait)
            {
                throw new InvalidOperationException(
                    $"The test database {TestDatabase.DatabaseName} is in use by another test run: {DescribeHolder(connection)}. " +
                    $"Waited {maxWait.TotalMinutes:0.##} minutes. Run the tests through scripts/test.ps1, which waits longer before the tests start.");
            }

            if (DateTime.UtcNow - lastReport >= ReportInterval)
            {
                TestContext.Progress.WriteLine(
                    $"Waiting for the test database lock, held by {DescribeHolder(connection)} ({waited.TotalSeconds:F0} s so far).");
                lastReport = DateTime.UtcNow;
            }

            Thread.Sleep(pollInterval);
        }
    }

    private static string ApplicationName()
    {
        var name = $"{ApplicationNamePrefix} pid {Environment.ProcessId} {RepositoryRoot()}";
        return name.Length <= ApplicationNameMaxLength ? name : name[..ApplicationNameMaxLength];
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && directory.GetFiles(SolutionPattern).Length == 0)
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? AppContext.BaseDirectory;
    }
}
