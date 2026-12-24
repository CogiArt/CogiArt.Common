// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Settings;

/// <summary>Lets one change of the speech settings at a time be decided and stored, all of it or nothing.</summary>
public interface ISpeechSettingsLock
{
    /// <param name="change">Reads, decides and stores; what it reads stays true until it is done</param>
    /// <param name="cancellationToken">Cancels the wait</param>
    Task<T> RunAsync<T>(Func<Task<T>> change, CancellationToken cancellationToken);
}
