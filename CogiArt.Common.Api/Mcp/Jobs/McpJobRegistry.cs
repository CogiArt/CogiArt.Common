// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp.Auth;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Mcp.Jobs;

/// <summary>
/// Runs the longer work of MCP tools as jobs, so a tool call can answer within its wait (<see cref="KcMcpLimits.JobWaitMilliseconds"/>) and
/// the caller asks again later. Each job runs in its own service scope with its own cancellation source, linked to the app's stopping
/// token; <see cref="CancelFor"/> cancels every running job of a token, and the token service calls it right after it wrote a revocation
/// (so a job that reacts to the cancellation already reads the token as revoked). Before the work starts the job reads its token (and
/// owner) once more, after it is registered: a revocation written between the sign-in and the start is then either seen by that read
/// or followed by a cancellation that finds the job, so the work never runs for a revoked token. A job must call
/// <see cref="McpJobContext.IsTokenActiveAsync"/> right before it persists anything. Its token and owner are read again when the work
/// ended: a job whose token is no longer active by then is cancelled and its result dropped.
/// <see cref="McpJobState.Cancelled"/> and <see cref="McpJobState.Failed"/> do not mean that nothing happened: the work may have run, in
/// part or to its end, and what it stored stays. Limits: <see cref="KcMcpLimits.JobsPerToken"/>
/// running per token, <see cref="KcMcpLimits.JobsPerOwner"/> per owner, <see cref="KcMcpLimits.JobsPerProcess"/> in the process, <see cref="KcMcpLimits.JobStartsPerTokenPerHour"/>
/// starts per token in a sliding hour. A finished job is kept for its token only, at most <see cref="KcMcpLimits.JobRetentionMinutes"/>
/// and <see cref="KcMcpLimits.MaxRetainedJobs"/> (oldest dropped first). A failing job is logged by its exception type only. A
/// singleton; a restart drops every job; the host's stop waits for cancelled jobs at most <see cref="KcMcpLimits.JobStopWaitSeconds"/>.
/// Per process: with several app instances (scale-out) every instance has its own jobs and
/// limits (the limits multiply by the number of instances) and a revocation cancels only the jobs of the instance that handled it;
/// jobs on other instances stop at their next <see cref="McpJobContext.IsTokenActiveAsync"/>.
/// </summary>
/// <param name="scopes">Creates each job's scope</param>
/// <param name="options">The limits</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives the type of a job's exception</param>
/// <param name="lifetime">Its stopping token cancels every job; absent only in a container without a host</param>
public sealed class McpJobRegistry(
    IServiceScopeFactory scopes,
    IOptions<CogiArtCommonOptions> options,
    TimeProvider time,
    ILogger<McpJobRegistry> logger,
    IHostApplicationLifetime? lifetime = null)
{
    private const string JobFailedMessage = "An MCP job failed ({ExceptionType})";
    private const string CheckFailedMessage = "An MCP job ended, but the check after its work failed ({ExceptionType}); its result was dropped.";
    private const string ResultDroppedMessage = "An MCP job ended after its token stopped being active or it was cancelled; its result was dropped.";
    private const string JobsOutlivedStopMessage = "{Count} MCP job(s) did not end within {Seconds} s of the stop; the host stops without them.";
    private static readonly TimeSpan StartWindow = TimeSpan.FromHours(1);

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, Job> _jobs = [];
    private readonly Dictionary<Guid, Queue<DateTimeOffset>> _starts = [];

    /// <param name="caller">The signed-in token the job belongs to</param>
    /// <param name="work">The work; it gets the job context and the job's cancellation token</param>
    public McpJobStart TryStart(McpCaller caller, Func<McpJobContext, CancellationToken, Task<JsonNode?>> work)
    {
        var limits = options.Value.Mcp.Limits;
        Job job;
        lock (_gate)
        {
            var now = time.GetUtcNow();
            Drop(now, limits);
            var running = _jobs.Values.Where(candidate => candidate.State == McpJobState.Running).ToList();
            var tokenJobs = running.Where(candidate => candidate.Caller.TokenId == caller.TokenId).ToList();
            if (tokenJobs.Count >= limits.JobsPerToken)
            {
                return new McpJobStart(McpJobStartOutcome.TokenBusy, tokenJobs.MaxBy(candidate => candidate.StartedUtc)!.Id);
            }

            if (running.Count(candidate => candidate.Caller.OwnerId == caller.OwnerId) >= limits.JobsPerOwner)
            {
                return new McpJobStart(McpJobStartOutcome.OwnerBusy, null);
            }

            if (running.Count >= limits.JobsPerProcess)
            {
                return new McpJobStart(McpJobStartOutcome.ProcessBusy, null);
            }

            var starts = _starts.TryGetValue(caller.TokenId, out var known) ? known : _starts[caller.TokenId] = new Queue<DateTimeOffset>();
            while (starts.TryPeek(out var oldest) && now - oldest >= StartWindow)
            {
                starts.Dequeue();
            }

            if (starts.Count >= limits.JobStartsPerTokenPerHour)
            {
                return new McpJobStart(McpJobStartOutcome.StartLimitReached, null);
            }

            starts.Enqueue(now);
            job = new Job(Guid.NewGuid(), caller, now.UtcDateTime, CancellationTokenSource.CreateLinkedTokenSource(lifetime?.ApplicationStopping ?? CancellationToken.None));
            _jobs[job.Id] = job;
            job.Run = Task.Run(() => RunAsync(job, work));
        }

        return new McpJobStart(McpJobStartOutcome.Started, job.Id);
    }

    /// <param name="jobId">The job</param>
    /// <param name="tokenId">The asking token; another token's job is not found</param>
    public McpJobStatus? Find(Guid jobId, Guid tokenId)
    {
        lock (_gate)
        {
            Drop(time.GetUtcNow(), options.Value.Mcp.Limits);
            return _jobs.TryGetValue(jobId, out var job) && job.Caller.TokenId == tokenId ? job.Status() : null;
        }
    }

    /// <summary>Waits until the job ended, at most <see cref="KcMcpLimits.JobWaitMilliseconds"/>, and returns its status then.</summary>
    /// <param name="jobId">The job</param>
    /// <param name="tokenId">The asking token</param>
    /// <param name="cancellationToken">Ends the wait early</param>
    public async Task<McpJobStatus?> WaitAsync(Guid jobId, Guid tokenId, CancellationToken cancellationToken)
    {
        Task? run;
        lock (_gate)
        {
            run = _jobs.TryGetValue(jobId, out var job) && job.Caller.TokenId == tokenId ? job.Run : null;
        }

        if (run is null)
        {
            return null;
        }

        var wait = TimeSpan.FromMilliseconds(options.Value.Mcp.Limits.JobWaitMilliseconds);
        await Task.WhenAny(run, Task.Delay(wait, cancellationToken)).ConfigureAwait(false);
        return Find(jobId, tokenId);
    }

    /// <summary>Cancels every running job of the token (called after its revocation is written); a job that ended meanwhile is
    /// skipped, the others are still cancelled.</summary>
    /// <param name="tokenId">The revoked token</param>
    public void CancelFor(Guid tokenId) => Cancel(job => job.Caller.TokenId == tokenId);

    /// <summary>Cancels every running job of the owner's tokens (called after all its tokens were revoked).</summary>
    /// <param name="ownerId">The owner whose tokens were revoked</param>
    public void CancelForOwner(int ownerId) => Cancel(job => job.Caller.OwnerId == ownerId);

    /// <summary>
    /// Cancels every running job and waits until they ended, at most <see cref="KcMcpLimits.JobStopWaitSeconds"/> on the real clock
    /// (or until <paramref name="cancellationToken"/>, the host's shutdown timeout); jobs still running then are logged by count only.
    /// </summary>
    /// <param name="cancellationToken">The host's stop token</param>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        Cancel(_ => true);
        List<Task> running;
        lock (_gate)
        {
            running = _jobs.Values.Where(job => job.State == McpJobState.Running).Select(job => job.Run).ToList();
        }

        var seconds = options.Value.Mcp.Limits.JobStopWaitSeconds;
        if (running.Count == 0 || seconds <= 0)
        {
            return;
        }

        try
        {
            await Task.WhenAll(running).WaitAsync(TimeSpan.FromSeconds(seconds), TimeProvider.System, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException)
        {
            logger.LogWarning(JobsOutlivedStopMessage, running.Count(task => !task.IsCompleted), seconds);
        }
    }

    private void Cancel(Func<Job, bool> matches)
    {
        List<Job> running;
        lock (_gate)
        {
            running = _jobs.Values.Where(job => matches(job) && job.State == McpJobState.Running).ToList();
        }

        foreach (var job in running)
        {
            try
            {
                job.Cancellation.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
        }
    }

    private async Task RunAsync(Job job, Func<McpJobContext, CancellationToken, Task<JsonNode?>> work)
    {
        var state = McpJobState.Failed;
        JsonNode? result = null;
        var worked = false;
        try
        {
            if (!await IsActiveAsync(job.Caller, job.Cancellation.Token))
            {
                state = McpJobState.Cancelled;
                return;
            }

            await using var scope = scopes.CreateAsyncScope();
            var context = new McpJobContext(job.Id, job.Caller, scope.ServiceProvider, cancellationToken => IsActiveAsync(job.Caller, cancellationToken));
            result = await work(context, job.Cancellation.Token);
            worked = true;
            state = await IsActiveAsync(job.Caller, job.Cancellation.Token) ? McpJobState.Succeeded : McpJobState.Cancelled;
            if (state == McpJobState.Cancelled)
            {
                logger.LogInformation(ResultDroppedMessage);
            }
        }
        catch (OperationCanceledException) when (job.Cancellation.IsCancellationRequested)
        {
            state = McpJobState.Cancelled;
            if (worked)
            {
                logger.LogInformation(ResultDroppedMessage);
            }
        }
        catch (Exception exception)
        {
            logger.LogWarning(worked ? CheckFailedMessage : JobFailedMessage, exception.GetType().Name);
        }
        finally
        {
            lock (_gate)
            {
                job.Finish(state, state == McpJobState.Succeeded ? result : null, time.GetUtcNow().UtcDateTime);
            }

            job.Cancellation.Dispose();
        }
    }

    private async Task<bool> IsActiveAsync(McpCaller caller, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IMcpTokenRepository>()
                   .IsActiveAsync(caller.TokenId, time.GetUtcNow().UtcDateTime, cancellationToken)
               && await scope.ServiceProvider.GetRequiredService<IMcpOwnerGate>().IsOwnerActiveAsync(caller.OwnerId, cancellationToken);
    }

    private void Drop(DateTimeOffset now, KcMcpLimits limits)
    {
        var retention = TimeSpan.FromMinutes(limits.JobRetentionMinutes);
        var finished = _jobs.Values.Where(job => job.FinishedUtc is not null).OrderBy(job => job.FinishedUtc).ToList();
        var surplus = finished.Count - limits.MaxRetainedJobs;
        foreach (var job in finished)
        {
            if (surplus-- > 0 || now.UtcDateTime - job.FinishedUtc!.Value >= retention)
            {
                _jobs.Remove(job.Id);
            }
        }

        foreach (var token in _starts.Where(entry => entry.Value.All(start => now - start >= StartWindow)).Select(entry => entry.Key).ToList())
        {
            _starts.Remove(token);
        }
    }

    private sealed class Job(Guid id, McpCaller caller, DateTime startedUtc, CancellationTokenSource cancellation)
    {
        public Guid Id { get; } = id;

        public McpCaller Caller { get; } = caller;

        public DateTime StartedUtc { get; } = startedUtc;

        public CancellationTokenSource Cancellation { get; } = cancellation;

        public Task Run { get; set; } = Task.CompletedTask;

        public McpJobState State { get; private set; } = McpJobState.Running;

        public DateTime? FinishedUtc { get; private set; }

        private JsonNode? Result { get; set; }

        public void Finish(McpJobState state, JsonNode? result, DateTime finishedUtc)
        {
            State = state;
            Result = result;
            FinishedUtc = finishedUtc;
        }

        public McpJobStatus Status() => new(Id, State, Result?.DeepClone(), StartedUtc, FinishedUtc);
    }
}
