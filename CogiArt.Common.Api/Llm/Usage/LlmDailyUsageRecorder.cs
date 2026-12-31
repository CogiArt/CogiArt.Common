// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Llm.Usage;

/// <summary>
/// Adds a finished call to the count in a scope of its own, never in the caller's database context. It waits at most
/// <see cref="LlmDailyUsageLimits.WriteLimit"/>, also when the store ignores the cancellation; a failure is logged with its type only
/// and the call stays uncounted.
/// </summary>
/// <param name="scopes">Creates the scope of one write</param>
/// <param name="logger">Receives the type of a failure</param>
public sealed class LlmDailyUsageRecorder(IServiceScopeFactory scopes, ILogger<LlmDailyUsageRecorder> logger) : ILlmCallRecorder
{
    internal TimeSpan WriteLimit { get; set; } = LlmDailyUsageLimits.WriteLimit;

    public async Task RecordAsync(LlmCallRecord call)
    {
        var write = Task.Run(() => WriteAsync(call));
        try
        {
            await write.WaitAsync(WriteLimit);
        }
        catch (Exception exception)
        {
            _ = write.ContinueWith(
                abandoned => abandoned.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            logger.LogWarning("A model call was not counted ({ExceptionType})", exception.GetType().Name);
        }
    }

    private async Task WriteAsync(LlmCallRecord call)
    {
        using var limit = new CancellationTokenSource(WriteLimit);
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ILlmDailyUsageStore>().AddAsync(call, limit.Token);
    }
}
