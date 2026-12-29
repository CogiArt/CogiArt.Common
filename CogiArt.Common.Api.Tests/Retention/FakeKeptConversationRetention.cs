// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Retention;

namespace CogiArt.Common.Api.Tests.Retention;

/// <summary>Stands for a sign-in-only app's own place of the kept value; the bytes outlive the hosts of one test.</summary>
internal sealed class FakeKeptConversationRetention : IKeptConversationRetention
{
    internal static byte[]? Kept { get; set; }

    public Task<byte[]?> ReadAsync(CancellationToken cancellationToken) => Task.FromResult(Kept);

    public Task ChangeAsync(Func<byte[]?, byte[]?> change, CancellationToken cancellationToken)
    {
        Kept = change(Kept) ?? Kept;
        return Task.CompletedTask;
    }
}
