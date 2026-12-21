// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Maintenance;

/// <summary>
/// The reset of every way in, run from the server's command line (access to the server is the proof of ownership).
/// </summary>
public interface IOwnerReset
{
    /// <summary>The database and its host, for the command line to name (never a password).</summary>
    string DatabaseName { get; }

    Task<bool> OwnerExistsAsync(CancellationToken cancellationToken);

    /// <summary>Removes the owner and every way in, lifts every lock and writes one reset row.</summary>
    /// <returns>Whether an owner existed before</returns>
    Task<bool> ResetAsync(DateTime occurredUtc);
}