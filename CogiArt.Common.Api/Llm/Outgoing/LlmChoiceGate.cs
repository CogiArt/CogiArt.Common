// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Outgoing;

/// <summary>
/// Lets one change of the AI settings at a time be checked and stored, so that none is stored on what another one changed after the
/// check. Registered as a singleton.
/// </summary>
internal sealed class LlmChoiceGate
{
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    internal async Task<T> RunAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            return await action();
        }
        finally
        {
            _semaphore.Release();
        }
    }
}
