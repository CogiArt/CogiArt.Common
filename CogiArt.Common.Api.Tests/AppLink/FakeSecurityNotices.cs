// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Notices;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>What an app was given to tell its owner.</summary>
internal sealed class FakeSecurityNotices : IOwnerSecurityNotices
{
    internal List<(Guid Id, OwnerSecurityNoticeKind Kind, string Name, DateTime OccurredUtc)> Told { get; } = [];

    internal Exception? Failure { get; set; }

    public Task NoticeAsync(Guid id, OwnerSecurityNoticeKind kind, string name, DateTime occurredUtc)
    {
        Told.Add((id, kind, name, occurredUtc));
        return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
    }
}
