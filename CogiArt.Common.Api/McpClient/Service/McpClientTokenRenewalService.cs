// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient.Remote;
using CogiArt.Common.Api.McpClient.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.McpClient.Service;

/// <summary>
/// Changes the secret of a connection the setup made, and nothing else: address, scope, tools and switches stay, and so does
/// <see cref="McpClientConnection.TokenSetUtc"/>, so waiting calls and running jobs go on. The renewed secret has to belong to the same
/// token (<see cref="McpClientConnection.RemoteTokenId"/>) and the connection has to be switched on. The old secret is kept beside the
/// renewed one until the other app was asked: it took the renewed one, or it refused that and still takes the old one, which then is in
/// use again. When it takes neither, the renewal is closed as failed and a new secret is due. When nothing is certain both stay and the
/// next run decides (<see cref="SettleAsync"/>). A change the owner makes meanwhile wins.
/// </summary>
/// <param name="repository">The area's store</param>
/// <param name="owner">The current owner</param>
/// <param name="protector">Encrypts and opens tokens</param>
/// <param name="remote">Asks the other app</param>
/// <param name="options">The deadline of a check</param>
/// <param name="time">The clock</param>
public sealed class McpClientTokenRenewalService(
    IMcpClientRepository repository, ICurrentOwnerId owner, McpClientTokenProtector protector, RemoteMcpServerClient remote,
    IOptions<CogiArtCommonOptions> options, TimeProvider time)
{
    /// <param name="connectionId">The connection</param>
    /// <param name="secret">The renewed secret as the other app gave it out</param>
    /// <param name="cancellationToken">Ends the question to the other app early; what is stored by then stays</param>
    public async Task<McpClientTokenRenewalOutcome> RenewAsync(Guid connectionId, McpTokenRenewal secret, CancellationToken cancellationToken)
    {
        if (await repository.FindAsync(owner.Value, connectionId, cancellationToken) is not { } connection)
        {
            return McpClientTokenRenewalOutcome.NotFound;
        }

        if (connection.RemoteTokenId is null)
        {
            return McpClientTokenRenewalOutcome.OwnersOwn;
        }

        if (!connection.Enabled)
        {
            return McpClientTokenRenewalOutcome.SwitchedOff;
        }

        if (!McpClientInputRules.IsTokenValid(secret.Token) || secret.ExpiresUtc.Kind != DateTimeKind.Utc || secret.ExpiresUtc <= Now())
        {
            await NoteFailureAsync(connectionId, cancellationToken);
            return McpClientTokenRenewalOutcome.InvalidSecret;
        }

        if (connection.RemoteTokenId != secret.Id)
        {
            await NoteFailureAsync(connectionId, cancellationToken);
            return McpClientTokenRenewalOutcome.OtherToken;
        }

        if (connection.PreviousTokenProtected is not null)
        {
            var earlier = await DecideAsync(connection, cancellationToken);
            if (earlier is McpClientTokenRenewalOutcome.Unconfirmed or McpClientTokenRenewalOutcome.ChangedMeanwhile)
            {
                return earlier == McpClientTokenRenewalOutcome.Unconfirmed ? McpClientTokenRenewalOutcome.EarlierUndecided : earlier;
            }
        }

        connection.PreviousTokenProtected = connection.TokenProtected;
        connection.PreviousDisplaySuffix = connection.DisplaySuffix;
        connection.PreviousTokenExpiresUtc = connection.TokenExpiresUtc;
        connection.TokenProtected = protector.Protect(secret.Token);
        connection.DisplaySuffix = McpClientInputRules.DisplaySuffix(secret.Token);
        connection.TokenExpiresUtc = secret.ExpiresUtc;
        connection.EndpointVersion++;
        return await SavedAsync(connection) ? await DecideAsync(connection, cancellationToken) : McpClientTokenRenewalOutcome.ChangedMeanwhile;
    }

    /// <summary>Decides an earlier renewal the other app could not confirm; does nothing when none is open.</summary>
    /// <param name="connectionId">The connection</param>
    /// <param name="cancellationToken">Ends the question to the other app early</param>
    /// <returns>What became of it; null when none was open or the connection is off or unknown</returns>
    public async Task<McpClientTokenRenewalOutcome?> SettleAsync(Guid connectionId, CancellationToken cancellationToken) =>
        await repository.FindAsync(owner.Value, connectionId, cancellationToken) is { Enabled: true, PreviousTokenProtected: not null } connection
            ? await DecideAsync(connection, cancellationToken)
            : null;

    /// <summary>Remembers since when renewing fails, for the owner; an earlier moment stays.</summary>
    /// <param name="connectionId">The connection</param>
    /// <param name="cancellationToken">Ends the read early</param>
    public async Task NoteFailureAsync(Guid connectionId, CancellationToken cancellationToken)
    {
        if (await repository.FindAsync(owner.Value, connectionId, cancellationToken) is { TokenRenewalFailedUtc: null } connection)
        {
            connection.TokenRenewalFailedUtc = Now();
            await SavedAsync(connection);
        }
    }

    public override string ToString() => nameof(McpClientTokenRenewalService);

    private async Task<McpClientTokenRenewalOutcome> DecideAsync(McpClientConnection connection, CancellationToken cancellationToken)
    {
        McpClientTokenRenewalOutcome outcome;
        var status = McpClientConnectionStatus.Ok;
        var failure = await AskAsync(connection, connection.TokenProtected, cancellationToken);
        if (failure is null)
        {
            connection.TokenRenewedUtc = Now();
            connection.TokenRenewalFailedUtc = null;
            outcome = McpClientTokenRenewalOutcome.Renewed;
        }
        else if (!IsRefusal(failure))
        {
            return McpClientTokenRenewalOutcome.Unconfirmed;
        }
        else
        {
            var kept = await AskAsync(connection, connection.PreviousTokenProtected!, cancellationToken);
            if (kept is null)
            {
                connection.TokenProtected = connection.PreviousTokenProtected!;
                connection.DisplaySuffix = connection.PreviousDisplaySuffix!;
                connection.TokenExpiresUtc = connection.PreviousTokenExpiresUtc;
                outcome = McpClientTokenRenewalOutcome.FellBack;
            }
            else if (IsRefusal(kept))
            {
                connection.TokenExpiresUtc = connection.EarliestTokenEndUtc;
                status = McpClientRemoteFailure.Unauthorized == failure || McpClientRemoteFailure.Unauthorized == kept
                    ? McpClientConnectionStatus.Unauthorized
                    : McpClientConnectionStatus.TokenUnreadable;
                outcome = McpClientTokenRenewalOutcome.BothRefused;
            }
            else
            {
                return McpClientTokenRenewalOutcome.Unconfirmed;
            }

            connection.TokenRenewalFailedUtc ??= Now();
        }

        connection.PreviousTokenProtected = null;
        connection.PreviousDisplaySuffix = null;
        connection.PreviousTokenExpiresUtc = null;
        connection.LastStatus = status;
        connection.LastCheckedUtc = Now();
        connection.EndpointVersion++;
        if (outcome == McpClientTokenRenewalOutcome.Renewed)
        {
            repository.AddAudit(new McpClientCall
            {
                OwnerId = connection.OwnerId, OccurredUtc = Now(), Kind = McpClientAuditKind.TokenRenewed, ConnectionId = connection.Id,
                ConnectionName = connection.Name,
            });
        }

        return await SavedAsync(connection) ? outcome : McpClientTokenRenewalOutcome.ChangedMeanwhile;
    }

    private static bool IsRefusal(McpClientRemoteFailure? failure) => failure is McpClientRemoteFailure.Unauthorized or McpClientRemoteFailure.TokenUnreadable;

    private async Task<McpClientRemoteFailure?> AskAsync(McpClientConnection connection, string stored, CancellationToken cancellationToken) =>
        protector.TryUnprotect(stored) is { } token
            ? (await remote.TestAsync(connection.BaseUrl, token, options.Value.McpClient.CheckDeadlineSeconds, cancellationToken)).Failure
            : McpClientRemoteFailure.TokenUnreadable;

    private async Task<bool> SavedAsync(McpClientConnection connection)
    {
        try
        {
            await repository.SaveAsync();
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            await repository.DiscardAsync(connection);
            return false;
        }
    }

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
