// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Speech.Cleanup;

/// <summary>
/// Talks to the local cleanup service (an OpenAI-compatible llama.cpp server).
/// </summary>
public interface ILocalCleanupClient
{
    /// <summary>True when the service answers its health check with success within a short time.</summary>
    /// <param name="serviceUrl">The normalised address of the service</param>
    /// <param name="cancellationToken">Ends the check</param>
    Task<bool> IsReadyAsync(string serviceUrl, CancellationToken cancellationToken);
}
