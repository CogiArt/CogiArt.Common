// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>Fails after a commit went through, as a connection lost on the way back would.</summary>
internal sealed class FailingCommitInterceptor : DbTransactionInterceptor
{
    internal bool Fails { get; set; }

    public override Task TransactionCommittedAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default) =>
        Fails ? throw new InvalidOperationException("The answer to the commit was lost.") : Task.CompletedTask;
}
