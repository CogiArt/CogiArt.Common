// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Core.Notices;

/// <summary>Hands a notice to the app, if it takes any. What it is about is stored already, so a failure is logged and changes nothing.</summary>
/// <param name="time">The moment of the notice</param>
/// <param name="logger">Receives the kind and the type of an exception, never the name</param>
/// <param name="notices">The app's way to the owner</param>
public sealed class OwnerSecurityNotifier(TimeProvider time, ILogger<OwnerSecurityNotifier> logger, IOwnerSecurityNotices? notices = null)
{
    public async Task TellAsync(Guid id, OwnerSecurityNoticeKind kind, string name)
    {
        if (notices is null)
        {
            return;
        }

        try
        {
            await notices.NoticeAsync(id, kind, name, time.GetUtcNow().UtcDateTime);
        }
        catch (Exception exception)
        {
            logger.LogError("The app could not take the security notice {Kind} ({ExceptionType})", kind, exception.GetType().Name);
        }
    }
}
