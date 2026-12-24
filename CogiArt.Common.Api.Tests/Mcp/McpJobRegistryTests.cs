// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Auth;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.Mcp.Jobs;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// The job registry: a job runs in its own scope and its result is kept for its token only; revoking the token (through the token
/// service, the owner route or a headless caller) writes the revocation first and then cancels the token's running jobs, so a job that
/// checks its token right before persisting sees it revoked; stopping the app cancels every job; the limits per token, per process and
/// per hour hold; finished jobs are dropped after their retention and beyond the maximum; a failing job logs its exception type only.
/// </summary>
[TestFixture]
[NonParallelizable]
public class McpJobRegistryTests
{
    private const int Owner = 7;
    private const int OtherOwner = 8;
    private const int ThirdOwner = 9;
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private WebApplication? _app;
    private HttpClient _client = null!;
    private ManualTimeProvider _time = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(Start);
        _logs = new LogCapture();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client?.Dispose();
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    [Test]
    public async Task A_job_runs_in_its_own_scope_and_only_its_token_sees_the_result()
    {
        await StartAsync();
        var caller = await CallerAsync();
        var other = await CallerAsync();

        var start = Registry.TryStart(caller, (context, _) =>
            Task.FromResult<JsonNode?>(new JsonObject { ["owner"] = context.Caller.OwnerId, ["scoped"] = context.Services.GetService<McpTokenService>() is not null }));

        start.Outcome.ShouldBe(McpJobStartOutcome.Started);
        var status = (await Registry.WaitAsync(start.JobId!.Value, caller.TokenId, CancellationToken.None)).ShouldNotBeNull();
        status.State.ShouldBe(McpJobState.Succeeded);
        status.Result!["owner"]!.GetValue<int>().ShouldBe(Owner);
        status.Result!["scoped"]!.GetValue<bool>().ShouldBeTrue();
        Registry.Find(start.JobId.Value, other.TokenId).ShouldBeNull();
    }

    [Test]
    public async Task Revoking_through_the_owner_route_cancels_the_running_job_after_the_revocation_is_written()
    {
        await StartAsync();
        var caller = await CallerAsync();
        var activeWhenCancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var working = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var start = Registry.TryStart(caller, async (context, cancellationToken) =>
        {
            working.SetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                activeWhenCancelled.SetResult(await context.IsTokenActiveAsync(CancellationToken.None));
                throw;
            }

            return null;
        });

        await working.Task.WaitAsync(TimeSpan.FromSeconds(10));
        using var revoke = await OwnerAsync(HttpMethod.Delete, $"{McpRoutes.Tokens}/{caller.TokenId}");

        (await activeWhenCancelled.Task.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBeFalse();
        var status = (await Registry.WaitAsync(start.JobId!.Value, caller.TokenId, CancellationToken.None)).ShouldNotBeNull();
        status.State.ShouldBe(McpJobState.Cancelled);
    }

    [Test]
    public async Task A_job_that_checks_its_token_before_persisting_sees_a_revocation_that_came_meanwhile()
    {
        await StartAsync();
        var caller = await CallerAsync();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var persisted = false;
        var start = Registry.TryStart(caller, async (context, _) =>
        {
            await gate.Task;
            if (await context.IsTokenActiveAsync(CancellationToken.None))
            {
                persisted = true;
            }

            return null;
        });

        await using (var scope = _app!.Services.CreateAsyncScope())
        {
            await new McpTokenRepository<McpOnlyTestDbContext>(scope.ServiceProvider.GetRequiredService<McpOnlyTestDbContext>())
                .RevokeAsync(caller.TokenId, _ => true, Start.UtcDateTime, CancellationToken.None);
        }

        gate.SetResult();
        await Registry.WaitAsync(start.JobId!.Value, caller.TokenId, CancellationToken.None);
        persisted.ShouldBeFalse();
    }

    [Test]
    public async Task A_result_is_not_given_out_when_another_process_revoked_the_token_while_the_job_worked()
    {
        await StartAsync();
        var caller = await CallerAsync();
        var working = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var start = Registry.TryStart(caller, async (_, _) =>
        {
            working.SetResult();
            await gate.Task;
            return JsonValue.Create("content");
        });
        await working.Task.WaitAsync(TimeSpan.FromSeconds(10));

        // Written past the registry, as a command in a process of its own does it: nothing cancels the job.
        await using (var scope = _app!.Services.CreateAsyncScope())
        {
            await new McpTokenRepository<McpOnlyTestDbContext>(scope.ServiceProvider.GetRequiredService<McpOnlyTestDbContext>())
                .RevokeAsync(caller.TokenId, _ => true, Start.UtcDateTime, CancellationToken.None);
        }

        gate.SetResult();
        var status = (await Registry.WaitAsync(start.JobId!.Value, caller.TokenId, CancellationToken.None)).ShouldNotBeNull();
        status.State.ShouldBe(McpJobState.Cancelled);
        status.Result.ShouldBeNull();
    }

    [Test]
    public async Task A_token_that_expired_while_the_job_worked_drops_the_result_and_the_log_says_so_without_content()
    {
        await StartAsync();
        var caller = await CallerAsync();
        var start = Registry.TryStart(caller, (_, _) =>
        {
            _time.Advance(TimeSpan.FromDays(90));
            return Task.FromResult<JsonNode?>(JsonValue.Create("content-4711"));
        });

        var status = (await Registry.WaitAsync(start.JobId!.Value, caller.TokenId, CancellationToken.None)).ShouldNotBeNull();

        status.State.ShouldBe(McpJobState.Cancelled);
        status.Result.ShouldBeNull();
        _logs.Messages.ShouldContain(message => message.Contains("result was dropped", StringComparison.Ordinal));
        _logs.AllText.ShouldNotContain(text => text.Contains("content-4711", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_check_that_fails_after_the_work_has_its_own_log_line()
    {
        var gate = new BreakableOwnerGate();
        await StartAsync(services: services => services.AddSingleton<IMcpOwnerGate>(gate));
        var caller = await CallerAsync();
        var start = Registry.TryStart(caller, (_, _) =>
        {
            gate.Broken = true;
            return Task.FromResult<JsonNode?>(JsonValue.Create("content-4711"));
        });

        var status = (await Registry.WaitAsync(start.JobId!.Value, caller.TokenId, CancellationToken.None)).ShouldNotBeNull();

        status.State.ShouldBe(McpJobState.Failed);
        status.Result.ShouldBeNull();
        _logs.Messages.ShouldContain(message =>
            message.Contains("check after its work failed", StringComparison.Ordinal) && message.Contains(nameof(TimeoutException), StringComparison.Ordinal));
        _logs.Messages.ShouldNotContain(message => message.Contains("An MCP job failed", StringComparison.Ordinal));
        _logs.AllText.ShouldNotContain(text => text.Contains(ProbeTools.SecretExceptionText, StringComparison.Ordinal));
    }

    [Test]
    public async Task A_job_that_finished_before_the_revocation_keeps_its_result()
    {
        await StartAsync();
        var caller = await CallerAsync();
        var start = Registry.TryStart(caller, (_, _) => Task.FromResult<JsonNode?>(JsonValue.Create("done")));
        await Registry.WaitAsync(start.JobId!.Value, caller.TokenId, CancellationToken.None);

        using var revoke = await OwnerAsync(HttpMethod.Delete, $"{McpRoutes.Tokens}/{caller.TokenId}");

        Registry.Find(start.JobId.Value, caller.TokenId)!.State.ShouldBe(McpJobState.Succeeded);
    }

    [Test]
    public async Task A_job_of_an_owner_the_app_disabled_reads_its_token_as_not_active_and_gives_out_no_result()
    {
        var gate = new SwitchableOwnerGate();
        await StartAsync(services: services => services.AddSingleton<IMcpOwnerGate>(gate));
        var caller = await CallerAsync();
        bool? active = null;
        var gateOpen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var working = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var start = Registry.TryStart(caller, async (context, _) =>
        {
            working.SetResult();
            await gateOpen.Task;
            active = await context.IsTokenActiveAsync(CancellationToken.None);
            return JsonValue.Create("content");
        });

        await working.Task.WaitAsync(TimeSpan.FromSeconds(10));
        gate.Disable(Owner);
        gateOpen.SetResult();

        var status = (await Registry.WaitAsync(start.JobId!.Value, caller.TokenId, CancellationToken.None)).ShouldNotBeNull();
        active.ShouldBe(false);
        status.State.ShouldBe(McpJobState.Cancelled);
        status.Result.ShouldBeNull();
    }

    [Test]
    public async Task Revoking_every_token_of_an_owner_cancels_the_owners_running_jobs_and_spares_other_owners()
    {
        await StartAsync();
        var caller = await CallerAsync();
        var other = await CallerAsync(OtherOwner);
        Func<McpJobContext, CancellationToken, Task<JsonNode?>> forever = async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return null;
        };
        var mine = Registry.TryStart(caller, forever);
        var theirs = Registry.TryStart(other, forever);

        await using (var scope = _app!.Services.CreateAsyncScope())
        {
            (await scope.ServiceProvider.GetRequiredService<McpTokenService>().RevokeAllForOwnerAsync(Owner, CancellationToken.None)).ShouldBe(1);
        }

        (await Registry.WaitAsync(mine.JobId!.Value, caller.TokenId, CancellationToken.None))!.State.ShouldBe(McpJobState.Cancelled);
        Registry.Find(theirs.JobId!.Value, other.TokenId)!.State.ShouldBe(McpJobState.Running);
        Registry.CancelFor(other.TokenId);
    }

    [Test]
    public async Task A_job_started_after_its_token_was_revoked_never_runs_its_work()
    {
        await StartAsync();
        var caller = await CallerAsync();
        await using (var scope = _app!.Services.CreateAsyncScope())
        {
            await new McpTokenRepository<McpOnlyTestDbContext>(scope.ServiceProvider.GetRequiredService<McpOnlyTestDbContext>())
                .RevokeAsync(caller.TokenId, _ => true, Start.UtcDateTime, CancellationToken.None);
        }

        var ran = false;
        var start = Registry.TryStart(caller, (_, _) =>
        {
            ran = true;
            return Task.FromResult<JsonNode?>(null);
        });

        var status = (await Registry.WaitAsync(start.JobId!.Value, caller.TokenId, CancellationToken.None)).ShouldNotBeNull();
        ran.ShouldBeFalse();
        status.State.ShouldBe(McpJobState.Cancelled);
    }

    [Test]
    public async Task Stopping_the_app_waits_for_a_cancelled_job_to_end()
    {
        await StartAsync();
        var caller = await CallerAsync();
        var ended = false;
        var working = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var start = Registry.TryStart(caller, async (_, cancellationToken) =>
        {
            working.SetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500), CancellationToken.None);
                ended = true;
                throw;
            }

            return null;
        });
        start.Outcome.ShouldBe(McpJobStartOutcome.Started);
        await working.Task.WaitAsync(TimeSpan.FromSeconds(10));

        await _app!.StopAsync();

        ended.ShouldBeTrue();
    }

    [Test]
    public async Task Stopping_the_app_waits_at_most_the_stop_wait_for_a_job_that_ignores_its_cancellation()
    {
        await StartAsync(limits => limits.JobStopWaitSeconds = 1);
        var caller = await CallerAsync();
        var release = new TaskCompletionSource<JsonNode?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var working = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Registry.TryStart(caller, (_, _) =>
        {
            working.SetResult();
            return release.Task;
        });
        await working.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var clock = System.Diagnostics.Stopwatch.StartNew();

        await _app!.StopAsync();

        clock.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(8));
        _logs.Messages.ShouldContain(message => message.Contains("did not end", StringComparison.Ordinal));
        release.SetResult(null);
    }

    [Test]
    public async Task Stopping_the_app_cancels_every_job()
    {
        await StartAsync();
        var caller = await CallerAsync();
        var start = Registry.TryStart(caller, async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return null;
        });

        _app!.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();

        var status = await Registry.WaitAsync(start.JobId!.Value, caller.TokenId, CancellationToken.None);
        status!.State.ShouldBe(McpJobState.Cancelled);
    }

    [Test]
    public async Task The_wait_for_a_job_is_set_in_milliseconds()
    {
        await StartAsync(limits => limits.JobWaitMilliseconds = 300);
        var caller = await CallerAsync();
        var hold = new TaskCompletionSource<JsonNode?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var start = Registry.TryStart(caller, (_, _) => hold.Task);
        var clock = System.Diagnostics.Stopwatch.StartNew();

        var status = (await Registry.WaitAsync(start.JobId!.Value, caller.TokenId, CancellationToken.None)).ShouldNotBeNull();

        clock.Stop();
        status.State.ShouldBe(McpJobState.Running);
        clock.ElapsedMilliseconds.ShouldBeInRange(250, 5000);
        hold.SetResult(null);
    }

    [Test]
    public async Task One_job_per_token_and_owner_two_per_process_and_a_start_limit_per_hour()
    {
        await StartAsync(limits =>
        {
            limits.JobStartsPerTokenPerHour = 2;
            limits.JobsPerProcess = 2;
        });
        var first = await CallerAsync();
        var sameOwner = await CallerAsync();
        var second = await CallerAsync(OtherOwner);
        var third = await CallerAsync(ThirdOwner);
        var hold = new TaskCompletionSource<JsonNode?>(TaskCreationOptions.RunContinuationsAsynchronously);

        var running = Registry.TryStart(first, (_, _) => hold.Task);
        Registry.TryStart(first, (_, _) => hold.Task).ShouldBe(new McpJobStart(McpJobStartOutcome.TokenBusy, running.JobId));
        Registry.TryStart(sameOwner, (_, _) => hold.Task).ShouldBe(new McpJobStart(McpJobStartOutcome.OwnerBusy, null));
        Registry.TryStart(second, (_, _) => hold.Task).Outcome.ShouldBe(McpJobStartOutcome.Started);
        Registry.TryStart(third, (_, _) => hold.Task).ShouldBe(new McpJobStart(McpJobStartOutcome.ProcessBusy, null));
        hold.SetResult(null);
        await Registry.WaitAsync(running.JobId!.Value, first.TokenId, CancellationToken.None);

        var again = Registry.TryStart(first, (_, _) => Task.FromResult<JsonNode?>(null));
        await Registry.WaitAsync(again.JobId!.Value, first.TokenId, CancellationToken.None);
        Registry.TryStart(first, (_, _) => Task.FromResult<JsonNode?>(null)).Outcome.ShouldBe(McpJobStartOutcome.StartLimitReached);

        _time.Advance(TimeSpan.FromHours(1));
        Registry.TryStart(first, (_, _) => Task.FromResult<JsonNode?>(null)).Outcome.ShouldBe(McpJobStartOutcome.Started);
    }

    [Test]
    public async Task Finished_jobs_are_dropped_after_their_retention_and_beyond_the_maximum()
    {
        await StartAsync(limits =>
        {
            limits.MaxRetainedJobs = 2;
            limits.JobStartsPerTokenPerHour = 10;
        });
        var caller = await CallerAsync();
        var ids = new List<Guid>();
        for (var job = 0; job < 3; job++)
        {
            var start = Registry.TryStart(caller, (_, _) => Task.FromResult<JsonNode?>(null));
            await Registry.WaitAsync(start.JobId!.Value, caller.TokenId, CancellationToken.None);
            ids.Add(start.JobId.Value);
            _time.Advance(TimeSpan.FromSeconds(1));
        }

        Registry.Find(ids[0], caller.TokenId).ShouldBeNull();
        Registry.Find(ids[2], caller.TokenId).ShouldNotBeNull();
        _time.Advance(TimeSpan.FromMinutes(30));
        Registry.Find(ids[2], caller.TokenId).ShouldBeNull();
    }

    [Test]
    public async Task A_failing_job_is_failed_and_the_log_names_only_the_exception_type()
    {
        await StartAsync();
        var caller = await CallerAsync();

        var start = Registry.TryStart(caller, (_, _) => throw new InvalidOperationException(ProbeTools.SecretExceptionText));

        (await Registry.WaitAsync(start.JobId!.Value, caller.TokenId, CancellationToken.None))!.State.ShouldBe(McpJobState.Failed);
        _logs.AllText.ShouldNotContain(text => text.Contains(ProbeTools.SecretExceptionText, StringComparison.Ordinal));
        _logs.Messages.ShouldContain(message => message.Contains(nameof(InvalidOperationException), StringComparison.Ordinal));
    }

    private sealed class BreakableOwnerGate : IMcpOwnerGate
    {
        internal bool Broken { get; set; }

        public Task<bool> IsOwnerActiveAsync(int ownerId, CancellationToken cancellationToken) =>
            Broken ? throw new TimeoutException(ProbeTools.SecretExceptionText) : Task.FromResult(true);
    }

    private McpJobRegistry Registry => _app!.Services.GetRequiredService<McpJobRegistry>();

    private async Task StartAsync(Action<KcMcpLimits>? limits = null, Action<IServiceCollection>? services = null)
    {
        _app = await McpTestHost.StartAsync(
            app => app.MapCogiArtCommonMcp(TestOwnerAuthenticationHandler.SchemeName),
            options => limits?.Invoke(options.Limits),
            services,
            _logs,
            _time);
        _client = _app.GetTestClient();
    }

    private async Task<McpCaller> CallerAsync(int owner = Owner)
    {
        using var response = await OwnerAsync(HttpMethod.Post, McpRoutes.Tokens, new { label = "jobs" }, owner);
        var created = (await response.Content.ReadFromJsonAsync<McpTokenCreated>()).ShouldNotBeNull();
        return new McpCaller(created.Id, owner, created.Scope);
    }

    private async Task<HttpResponseMessage> OwnerAsync(HttpMethod method, string path, object? body = null, int owner = Owner)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        request.Headers.TryAddWithoutValidation(TestOwnerAuthenticationHandler.Header, owner.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return await _client.SendAsync(request);
    }
}
