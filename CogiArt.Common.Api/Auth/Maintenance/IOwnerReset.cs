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

    /// <summary>Whose sign-in the stored owner has; the mark in the row alone decides, not the setting.</summary>
    Task<OwnerOrigin> OwnerOriginAsync(CancellationToken cancellationToken);

    /// <summary>Removes the owner and every way in, lifts every lock and writes one reset row.</summary>
    /// <returns>Whether an owner existed before</returns>
    Task<bool> ResetAsync(DateTime occurredUtc);

    /// <summary>False for an app that cannot take its sign-in from a house.</summary>
    bool CanSignInAtHouse { get; }

    /// <returns>True while the owner row carries the house's mark or a link to a house is stored</returns>
    Task<bool> HasHouseTraceAsync(CancellationToken cancellationToken);

    /// <returns>True while the database is older than the program</returns>
    Task<bool> HasPendingMigrationsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Takes the sign-in back from the house, without asking it: in one transaction the link to it, the owner row with its mark,
    /// password, authenticator and recovery codes, every session, MCP token, paired device and waiting connection code go and every lock is lifted. What the
    /// owner made stays. The next start, with the setting off, asks for the setup.
    /// </summary>
    Task ReturnFromHouseAsync(DateTime occurredUtc);
}