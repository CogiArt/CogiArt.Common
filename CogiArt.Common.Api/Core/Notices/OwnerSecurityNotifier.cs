// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Core.Notices;

/// <summary>
/// Hands a notice to the app, if it takes any, in a scope of its own, so what the app stores there is apart from the request. What the
/// notice is about is stored already, so a failure, or an app that takes longer than <see cref="Limit"/>, is logged and changes nothing.
/// </summary>
/// <param name="time">The moment of the notice and its time limit</param>
/// <param name="logger">Receives the kind and the type of an exception, never the name</param>
/// <param name="scopes">Opens the scope the app's <see cref="IOwnerSecurityNotices"/> is taken from</param>
public sealed class OwnerSecurityNotifier(TimeProvider time, ILogger<OwnerSecurityNotifier> logger, IServiceScopeFactory scopes)
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    /// <param name="id">Names the notice; the same id again repeats it</param>
    /// <param name="kind">What happened</param>
    /// <param name="name">The app or service it is about</param>
    /// <param name="happenedUtc">When it happened; now when left out</param>
    /// <returns>
    /// True when the app has stored it. False after a failure, after the time limit (the app may still store it then) and in an app that
    /// takes no notices
    /// </returns>
    public async Task<bool> TellAsync(Guid id, OwnerSecurityNoticeKind kind, string name, DateTime? happenedUtc = null)
    {
        var occurredUtc = happenedUtc ?? Now();
        var taken = false;
        return await WithinLimitAsync(kind, async () => taken = await HandOverAsync(id, kind, name, occurredUtc)) && taken;
    }

    /// <summary>Hands over one notice after the other, all within one time limit. One the app refuses does not hold back the next.</summary>
    /// <param name="kind">What happened</param>
    /// <param name="names">The apps or services it is about, one notice each</param>
    public Task TellEachAsync(OwnerSecurityNoticeKind kind, IReadOnlyList<string> names)
    {
        var occurredUtc = Now();
        return names.Count == 0 ? Task.CompletedTask : WithinLimitAsync(kind, async () =>
        {
            foreach (var name in names)
            {
                try
                {
                    await HandOverAsync(Guid.NewGuid(), kind, name, occurredUtc);
                }
                catch (Exception exception)
                {
                    LogFailure(kind, exception);
                }
            }
        });
    }

    private async Task<bool> WithinLimitAsync(OwnerSecurityNoticeKind kind, Func<Task> handOver)
    {
        try
        {
            // On a thread of its own: also an app that blocks is left after the limit.
            await Task.Run(handOver).WaitAsync(Limit, time);
            return true;
        }
        catch (Exception exception)
        {
            LogFailure(kind, exception);
            return false;
        }
    }

    private async Task<bool> HandOverAsync(Guid id, OwnerSecurityNoticeKind kind, string name, DateTime occurredUtc)
    {
        await using var scope = scopes.CreateAsyncScope();
        if (scope.ServiceProvider.GetService<IOwnerSecurityNotices>() is not { } notices)
        {
            return false;
        }

        await notices.NoticeAsync(id, kind, name, occurredUtc);
        return true;
    }

    private void LogFailure(OwnerSecurityNoticeKind kind, Exception exception) =>
        logger.LogError("The app could not take the security notice {Kind} ({ExceptionType})", kind, exception.GetType().Name);

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
