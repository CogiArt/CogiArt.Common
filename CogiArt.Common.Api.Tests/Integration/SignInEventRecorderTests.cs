// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The sign-in log: a row holds the moment, the kind and outcome, the method, the address, the device and the session only; a failed
/// attempt that locked counters adds one lock row per scope; a failing write never fails the step and is logged by exception type only;
/// the list is the newest first; the sweep deletes rows older than 180 days.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SignInEventRecorderTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private static readonly SignInDevice Device = new(DevicePlatform.Linux, DeviceBrowser.Firefox, "2001:db8::1");
    private ManualTimeProvider _time = null!;
    private LogCapture _log = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(Start);
        _log = new LogCapture();
    }

    [Test]
    public async Task A_failure_that_locked_writes_the_attempt_and_one_row_per_locked_scope()
    {
        await using var context = TestDatabase.CreateAuthContext();
        var recorder = Recorder(new SignInEventRepository<AuthTestDbContext>(context));
        var session = Guid.NewGuid();

        await recorder.RecordFailureAsync(
            SignInEventKind.SignIn, OwnerAuthMethod.Password, Device, session,
            new AuthThrottleReservation(null, [AuthThrottleScope.Address, AuthThrottleScope.PasswordPath]));

        var rows = await context.Set<SignInEvent>().AsNoTracking().ToListAsync();
        rows.Select(row => row.Kind).ShouldBe(
            [SignInEventKind.SignIn, SignInEventKind.AddressLocked, SignInEventKind.PasswordPathLocked], ignoreOrder: true);
        rows.ShouldAllBe(row => row.Outcome == SignInEventOutcome.Failed && row.Ip == "2001:db8::1" && row.SessionId == session
            && row.OccurredUtc == Start.UtcDateTime && row.DevicePlatform == DevicePlatform.Linux);
    }

    [Test]
    public async Task A_failing_write_never_fails_the_step_and_logs_the_exception_type_only()
    {
        await using var context = TestDatabase.CreateAuthContext();
        await context.DisposeAsync();
        var recorder = Recorder(new SignInEventRepository<AuthTestDbContext>(context));

        await Should.NotThrowAsync(() => recorder.RecordAsync(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, null, Device, null));

        _log.Messages.ShouldHaveSingleItem().ShouldContain(nameof(ObjectDisposedException));
        _log.Exceptions.ShouldBeEmpty();
    }

    [Test]
    public async Task The_list_is_the_newest_first_and_the_sweep_deletes_rows_older_than_half_a_year()
    {
        await using var context = TestDatabase.CreateAuthContext();
        var repository = new SignInEventRepository<AuthTestDbContext>(context);
        var recorder = Recorder(repository);
        await recorder.RecordAsync(SignInEventKind.Setup, SignInEventOutcome.Succeeded, null, Device, null);
        _time.Advance(TimeSpan.FromDays(181));
        await recorder.RecordAsync(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Password, Device, null);

        var page = await repository.ListAsync(1, 10, CancellationToken.None);
        page.TotalCount.ShouldBe(2);
        page.Items.Select(row => row.Kind).ShouldBe([SignInEventKind.SignIn, SignInEventKind.Setup]);

        (await repository.DeleteOlderThanAsync(_time.GetUtcNow().UtcDateTime.AddDays(-SignInEventDefaults.RetentionDays), CancellationToken.None))
            .ShouldBe(1);
    }

    private SignInEventRecorder Recorder(ISignInEventRepository repository) =>
        new(repository, _time, new CapturingLogger<SignInEventRecorder>(_log));
}