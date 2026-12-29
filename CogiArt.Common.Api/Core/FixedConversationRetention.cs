// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core;

/// <summary>A retention with a set value, for the tests of an app.</summary>
/// <param name="days">The days in force; null stands for a value not read yet</param>
public sealed class FixedConversationRetention(int? days = KcConversationRetention.DefaultDays) : IConversationRetention
{
    public int? Days { get; set; } = days;

    public DateTime? ExpiredAtOrBefore(DateTime nowUtc) => Days is { } held ? nowUtc.AddDays(-held) : null;

    public Task<DateTime?> ExpiredAtOrBeforeFreshAsync(DateTime nowUtc, CancellationToken cancellationToken) =>
        Task.FromResult(ExpiredAtOrBefore(nowUtc));
}
