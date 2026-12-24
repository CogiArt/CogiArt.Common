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

    public async Task TellAsync(Guid id, OwnerSecurityNoticeKind kind, string name)
    {
        var occurredUtc = time.GetUtcNow().UtcDateTime;
        try
        {
            // On a thread of its own: also an app that blocks is left after the limit.
            await Task.Run(() => HandOverAsync(id, kind, name, occurredUtc)).WaitAsync(Limit, time);
        }
        catch (Exception exception)
        {
            logger.LogError("The app could not take the security notice {Kind} ({ExceptionType})", kind, exception.GetType().Name);
        }
    }

    private async Task HandOverAsync(Guid id, OwnerSecurityNoticeKind kind, string name, DateTime occurredUtc)
    {
        await using var scope = scopes.CreateAsyncScope();
        if (scope.ServiceProvider.GetService<IOwnerSecurityNotices>() is { } notices)
        {
            await notices.NoticeAsync(id, kind, name, occurredUtc);
        }
    }
}
