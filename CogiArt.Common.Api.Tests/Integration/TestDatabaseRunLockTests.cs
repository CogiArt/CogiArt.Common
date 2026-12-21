// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Npgsql;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// Pins the run lock of the test database: the lock lives in the maintenance database on an unpooled connection, and once a run has
/// touched the test database no other session can take the same advisory key.
/// </summary>
[TestFixture]
[NonParallelizable]
public class TestDatabaseRunLockTests
{
    private const string SampleConnection = "Host=db.example;Port=6543;Database=cogiart_common_test;Username=tester;Password=secret";
    private const string SampleHost = "db.example";
    private const int SamplePort = 6543;
    private const string SampleUser = "tester";
    private const string TestScript = "scripts/test.ps1";
    private static readonly TimeSpan ShortWait = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan ShortPoll = TimeSpan.FromMilliseconds(100);

    [Test]
    public void Maintenance_connection_keeps_server_and_user_but_uses_postgres_unpooled()
    {
        var builder = new NpgsqlConnectionStringBuilder(TestDatabaseRunLock.MaintenanceConnectionString(SampleConnection));

        builder.Database.ShouldBe(TestDatabaseRunLock.MaintenanceDatabase);
        builder.Pooling.ShouldBeFalse();
        builder.Host.ShouldBe(SampleHost);
        builder.Port.ShouldBe(SamplePort);
        builder.Username.ShouldBe(SampleUser);
        builder.ApplicationName.ShouldNotBeNull();
        builder.ApplicationName.ShouldStartWith(TestDatabaseRunLock.ApplicationNamePrefix);
        builder.ApplicationName.ShouldContain(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Test]
    public void Another_session_cannot_take_the_key_while_this_run_holds_it()
    {
        var testConnection = TestDatabase.ConnectionString;

        using var other = new NpgsqlConnection(TestDatabaseRunLock.MaintenanceConnectionString(testConnection));
        other.Open();

        TestDatabaseRunLock.TryLock(other).ShouldBeFalse();
        TestDatabaseRunLock.DescribeHolder(other).ShouldContain($"pid {Environment.ProcessId} ");
    }

    [Test]
    public void A_waiter_behind_the_holder_gives_up_after_its_limit_and_names_the_holder()
    {
        var testConnection = TestDatabase.ConnectionString;

        using var waiter = new NpgsqlConnection(TestDatabaseRunLock.MaintenanceConnectionString(testConnection));
        waiter.Open();

        var failure = Should.Throw<InvalidOperationException>(
            () => TestDatabaseRunLock.WaitForLock(waiter, ShortWait, ShortPoll));
        failure.Message.ShouldContain(TestDatabase.DatabaseName);
        failure.Message.ShouldContain($"pid {Environment.ProcessId} ");
        failure.Message.ShouldContain(TestScript);
    }
}
