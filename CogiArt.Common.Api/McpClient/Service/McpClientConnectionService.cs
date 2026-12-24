// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient.Address;
using CogiArt.Common.Api.McpClient.Remote;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.McpClient.Tools;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.McpClient.Service;

/// <summary>
/// The owner's management of connections: list (never a token, only its last four characters), add (key, label, address, token; the
/// address rule and the owner's limit), rename or switch on and off, change the address (only together with a new token: the old one
/// is dropped, every tool goes back to new and off, the accepted server is forgotten), replace the token, delete (tools go with it, the
/// audit stays). A token may come with the moment it expires (UTC, not past); a new token without one clears the old moment. A token
/// or address entered here ends the tie to the setup that made the connection (<see cref="McpClientConnection.RemoteTokenId"/>). Every
/// change writes an audit row without any secret.
/// </summary>
/// <param name="repository">The area's store</param>
/// <param name="owner">The current owner</param>
/// <param name="protector">Encrypts tokens</param>
/// <param name="self">The app's own addresses</param>
/// <param name="options">The library options</param>
/// <param name="time">The clock</param>
public sealed class McpClientConnectionService(
    IMcpClientRepository repository, ICurrentOwnerId owner, McpClientTokenProtector protector, McpClientSelfAddressReader self,
    IOptions<CogiArtCommonOptions> options, TimeProvider time)
{
    public async Task<IReadOnlyList<McpClientConnectionSummary>> ListAsync(CancellationToken cancellationToken)
    {
        var summaries = new List<McpClientConnectionSummary>();
        foreach (var connection in await repository.ListAsync(owner.Value, cancellationToken))
        {
            summaries.Add(Summary(connection, await repository.ToolsAsync(connection.Id, cancellationToken)));
        }

        return summaries;
    }

    public Task<McpClientConnectionResult> AddAsync(
        string? key, string? name, string? baseUrl, string? token, bool? reachesOutside = null, DateTime? tokenExpiresUtc = null) =>
        AddAsync(key, name, baseUrl, token, reachesOutside, tokenExpiresUtc, null);

    /// <summary>
    /// The setup's way: adds the connection tied to the other app's token, or gives the one a setup made its new secret and, when it
    /// moved, its new address. Answers KeyTaken for a connection the owner made or changed, and ConsentNeeded while the owner's no stands,
    /// unless <paramref name="again"/> says that the user gave a new yes. Only for a connection it adds, <paramref name="staysInside"/>
    /// switches "can pass things on" off.
    /// </summary>
    internal async Task<McpClientConnectionResult> SetUpAsync(
        string key, string name, string baseUrl, McpTokenRenewal secret, bool staysInside, bool again, CancellationToken cancellationToken)
    {
        var stored = (await repository.ListAsync(owner.Value, cancellationToken)).SingleOrDefault(row => row.Key == key);
        if (stored is { SetupTokenId: null })
        {
            return new(McpClientConnectionOutcome.KeyTaken);
        }

        if (!again && await repository.FindRefusalAsync(owner.Value, key, cancellationToken) is not null)
        {
            return new(McpClientConnectionOutcome.ConsentNeeded);
        }

        if (stored is null)
        {
            return await AddAsync(key, name, baseUrl, secret.Token, staysInside ? false : null, secret.ExpiresUtc, secret.Id);
        }

        if (AddressOutcome(baseUrl, out var normalized) is { } refused)
        {
            return new(refused);
        }

        return string.Equals(normalized, stored.BaseUrl, StringComparison.Ordinal)
            ? await ReplaceTokenAsync(stored.Id, secret.Token, secret.ExpiresUtc, secret.Id)
            : await ChangeEndpointAsync(stored.Id, baseUrl, secret.Token, secret.ExpiresUtc, secret.Id);
    }

    private async Task<McpClientConnectionResult> AddAsync(
        string? key, string? name, string? baseUrl, string? token, bool? reachesOutside, DateTime? tokenExpiresUtc, Guid? remoteTokenId)
    {
        if (!McpClientInputRules.IsKeyValid(key))
        {
            return new(McpClientConnectionOutcome.InvalidKey);
        }

        if (McpClientInputRules.Name(name) is not { } label)
        {
            return new(McpClientConnectionOutcome.InvalidName);
        }

        if (AddressOutcome(baseUrl, out var normalized) is { } refused)
        {
            return new(refused);
        }

        if (!McpClientInputRules.IsTokenValid(token))
        {
            return new(McpClientConnectionOutcome.InvalidToken);
        }

        if (!IsExpiryValid(tokenExpiresUtc))
        {
            return new(McpClientConnectionOutcome.InvalidTokenExpiry);
        }

        var now = Now();
        var connection = new McpClientConnection
        {
            Id = Guid.NewGuid(), OwnerId = owner.Value, Key = key!, Name = label, BaseUrl = normalized!, TokenProtected = protector.Protect(token!),
            DisplaySuffix = McpClientInputRules.DisplaySuffix(token!), TokenSetUtc = now, TokenExpiresUtc = tokenExpiresUtc, Enabled = true, ReachesOutside = reachesOutside ?? true, CreatedUtc = now, UpdatedUtc = now,
        };
        connection.Tie(remoteTokenId);
        await ForgetRefusalAsync(connection.Key);
        McpClientCall[] audits = reachesOutside == false
            ? [Audit(McpClientAuditKind.ConnectionAdded, connection), Audit(McpClientAuditKind.OutwardSwitchedOff, connection)]
            : [Audit(McpClientAuditKind.ConnectionAdded, connection)];
        var outcome = await repository.AddAsync(connection, options.Value.McpClient.MaxConnections, audits);

        return outcome switch
        {
            McpClientAddOutcome.Added => new(McpClientConnectionOutcome.Saved, Summary(connection, [])),
            McpClientAddOutcome.KeyTaken => new(McpClientConnectionOutcome.KeyTaken),
            _ => new(McpClientConnectionOutcome.TooManyConnections),
        };
    }

    public async Task<McpClientConnectionResult> UpdateAsync(Guid id, string? name, bool enabled, bool? reachesOutside = null)
    {
        if (McpClientInputRules.Name(name) is not { } label)
        {
            return new(McpClientConnectionOutcome.InvalidName);
        }

        var connection = await repository.FindAsync(owner.Value, id, CancellationToken.None);
        if (connection is null)
        {
            return new(McpClientConnectionOutcome.NotFound);
        }

        connection.Name = label;
        connection.Enabled = enabled;
        if (reachesOutside == false && (connection.ReachesOutside ?? true))
        {
            repository.AddAudit(Audit(McpClientAuditKind.OutwardSwitchedOff, connection));
        }

        connection.ReachesOutside = reachesOutside ?? connection.ReachesOutside;
        connection.UpdatedUtc = Now();
        repository.AddAudit(Audit(McpClientAuditKind.ConnectionChanged, connection));
        await repository.SaveAsync();
        return new(McpClientConnectionOutcome.Saved, Summary(connection, await repository.ToolsAsync(id, CancellationToken.None)));
    }

    public Task<McpClientConnectionResult> ChangeEndpointAsync(Guid id, string? baseUrl, string? token, DateTime? tokenExpiresUtc = null) =>
        ChangeEndpointAsync(id, baseUrl, token, tokenExpiresUtc, null);

    private async Task<McpClientConnectionResult> ChangeEndpointAsync(
        Guid id, string? baseUrl, string? token, DateTime? tokenExpiresUtc, Guid? remoteTokenId)
    {
        if (AddressOutcome(baseUrl, out var normalized) is { } refused)
        {
            return new(refused);
        }

        if (!McpClientInputRules.IsTokenValid(token))
        {
            return new(McpClientConnectionOutcome.InvalidToken);
        }

        if (!IsExpiryValid(tokenExpiresUtc))
        {
            return new(McpClientConnectionOutcome.InvalidTokenExpiry);
        }

        var connection = await repository.FindAsync(owner.Value, id, CancellationToken.None);
        if (connection is null)
        {
            return new(McpClientConnectionOutcome.NotFound);
        }

        if (remoteTokenId is not null && connection.SetupTokenId is null)
        {
            return new(McpClientConnectionOutcome.KeyTaken);
        }

        var now = Now();
        connection.BaseUrl = normalized!;
        SetToken(connection, token!, tokenExpiresUtc, now, remoteTokenId);
        connection.ServerName = null;
        connection.ServerVersion = null;
        connection.ProtocolVersion = null;
        connection.ScopesSeen = null;
        connection.ReachesOutside = true;
        connection.LastCheckedUtc = null;
        connection.LastStatus = McpClientConnectionStatus.NeverChecked;
        var tools = await repository.ToolsAsync(id, CancellationToken.None);
        if (remoteTokenId is null)
        {
            connection.AcceptedServerName = null;
            connection.AcceptedServerVersion = null;
            foreach (var tool in tools)
            {
                Forget(tool);
            }
        }
        else
        {
            // The same app moved: what the owner switched off stays off, the rest asks again and runs only unchanged and under the same server name.
            foreach (var tool in tools.Where(tool => tool.Policy == McpClientToolPolicy.Allowed))
            {
                tool.Policy = McpClientToolPolicy.Confirm;
            }

            await ForgetRefusalAsync(connection.Key);
        }

        repository.AddAudit(Audit(McpClientAuditKind.EndpointChanged, connection));
        await repository.SaveAsync();
        return new(McpClientConnectionOutcome.Saved, Summary(connection, tools));
    }

    public Task<McpClientConnectionResult> ReplaceTokenAsync(Guid id, string? token, DateTime? tokenExpiresUtc = null) =>
        ReplaceTokenAsync(id, token, tokenExpiresUtc, null);

    private async Task<McpClientConnectionResult> ReplaceTokenAsync(Guid id, string? token, DateTime? tokenExpiresUtc, Guid? remoteTokenId)
    {
        if (!McpClientInputRules.IsTokenValid(token))
        {
            return new(McpClientConnectionOutcome.InvalidToken);
        }

        if (!IsExpiryValid(tokenExpiresUtc))
        {
            return new(McpClientConnectionOutcome.InvalidTokenExpiry);
        }

        var connection = await repository.FindAsync(owner.Value, id, CancellationToken.None);
        if (connection is null)
        {
            return new(McpClientConnectionOutcome.NotFound);
        }

        if (remoteTokenId is not null && connection.SetupTokenId is null)
        {
            return new(McpClientConnectionOutcome.KeyTaken);
        }

        SetToken(connection, token!, tokenExpiresUtc, Now(), remoteTokenId);
        if (remoteTokenId is not null)
        {
            await ForgetRefusalAsync(connection.Key);
        }

        repository.AddAudit(Audit(McpClientAuditKind.TokenReplaced, connection));
        await repository.SaveAsync();
        return new(McpClientConnectionOutcome.Saved, Summary(connection, await repository.ToolsAsync(id, CancellationToken.None)));
    }

    /// <returns>False only when the connection exists and the owner said it stays inside</returns>
    public async Task<bool> ReachesOutsideAsync(Guid id, CancellationToken cancellationToken) =>
        (await repository.FindAsync(owner.Value, id, cancellationToken))?.ReachesOutside ?? true;

    public async Task<bool> DeleteAsync(Guid id)
    {
        var connection = await repository.FindAsync(owner.Value, id, CancellationToken.None);
        if (connection is null)
        {
            return false;
        }

        var audit = Audit(McpClientAuditKind.ConnectionDeleted, connection);
        audit.ConnectionId = null;
        var ofAnApp = connection.RemoteTokenId is not null || options.Value.McpClient.AppPartners.Any(partner => partner.App == connection.Key);
        return await repository.DeleteAsync(owner.Value, id, audit, ofAnApp ? Refusal(connection.Key) : null);
    }

    /// <summary>
    /// For after a restore, when old rows count again: takes the secret of every connection a setup made and writes the owner's no to every
    /// partner without a connection of the owner's own, so only a new yes connects again. Name, switches and tool decisions stay.
    /// </summary>
    /// <returns>How many connections lost their secret</returns>
    internal async Task<int> SeparateAllAsync(CancellationToken cancellationToken)
    {
        var connections = await repository.ListAsync(owner.Value, cancellationToken);
        var separated = connections.Where(connection => connection.SetupTokenId is not null).ToList();
        var apps = options.Value.McpClient.AppPartners.Select(partner => partner.App)
            .Except(connections.Select(connection => connection.Key), StringComparer.Ordinal)
            .Concat(separated.Select(connection => connection.Key));
        foreach (var app in apps)
        {
            if (await repository.FindRefusalAsync(owner.Value, app, cancellationToken) is null)
            {
                repository.AddRefusal(Refusal(app));
            }
        }

        foreach (var connection in separated)
        {
            connection.TokenProtected = string.Empty;
            connection.DisplaySuffix = string.Empty;
            connection.TokenExpiresUtc = null;
            connection.PreviousTokenProtected = null;
            connection.PreviousDisplaySuffix = null;
            connection.PreviousTokenExpiresUtc = null;
            connection.LastStatus = McpClientConnectionStatus.TokenUnreadable;
            connection.UpdatedUtc = Now();
            connection.EndpointVersion++;
            repository.AddAudit(Audit(McpClientAuditKind.ConnectionSeparated, connection));
        }

        await repository.SaveAsync();
        return separated.Count;
    }

    public override string ToString() => nameof(McpClientConnectionService);

    internal static McpClientConnectionSummary Summary(McpClientConnection connection, IReadOnlyList<McpClientTool> tools)
    {
        var states = tools.Select(McpClientToolStates.Of).ToList();
        var counts = new McpClientToolCounts(
            states.Count(state => state == McpClientToolState.Accepted), states.Count(state => state == McpClientToolState.New),
            states.Count(state => state == McpClientToolState.Changed), states.Count(state => state == McpClientToolState.Gone),
            states.Count(state => state == McpClientToolState.Unusable));
        return new McpClientConnectionSummary(
            connection.Id, connection.Key, connection.Name, connection.BaseUrl, connection.DisplaySuffix, connection.TokenSetUtc, connection.Enabled,
            connection.ServerName, connection.ServerVersion, connection.AcceptedServerName, connection.AcceptedServerVersion,
            McpClientToolStates.ServerChanged(connection), connection.ProtocolVersion, McpClientTokenScopes.Parse(connection.ScopesSeen), connection.LastCheckedUtc,
            connection.LastStatus, counts, connection.ReachesOutside ?? true, connection.EarliestTokenEndUtc,
            connection.TokenRenewedUtc, connection.TokenRenewalFailedUtc, connection.SetupTokenId is not null);
    }

    internal static void Forget(McpClientTool tool)
    {
        tool.AcceptedFingerprint = null;
        tool.AcceptedTitle = null;
        tool.AcceptedDescription = null;
        tool.AcceptedInputSchema = null;
        tool.AcceptedReadOnlyHint = null;
        tool.AcceptedUtc = null;
        tool.Policy = McpClientToolPolicy.Off;
    }

    private McpClientConnectionOutcome? AddressOutcome(string? baseUrl, out string? normalized) =>
        McpClientAddressRule.Check(
            baseUrl, options.Value.McpClient.AllowedHttpsHosts, self.Read(), out normalized,
            options.Value.Hosting.IsServer) switch
        {
            McpClientAddressCheck.Ok => null,
            McpClientAddressCheck.NotLoopback => McpClientConnectionOutcome.BaseUrlNotLoopback,
            McpClientAddressCheck.HostNotAllowed => McpClientConnectionOutcome.HostNotAllowed,
            McpClientAddressCheck.IsSelf => McpClientConnectionOutcome.BaseUrlIsSelf,
            McpClientAddressCheck.HttpRefused => McpClientConnectionOutcome.HttpNotOnServer,
            _ => McpClientConnectionOutcome.InvalidBaseUrl,
        };

    private void SetToken(McpClientConnection connection, string token, DateTime? expiresUtc, DateTime now, Guid? remoteTokenId)
    {
        connection.TokenProtected = protector.Protect(token);
        connection.DisplaySuffix = McpClientInputRules.DisplaySuffix(token);
        connection.TokenSetUtc = now;
        connection.TokenExpiresUtc = expiresUtc;
        connection.Tie(remoteTokenId);
        connection.TokenRenewedUtc = null;
        connection.TokenRenewalFailedUtc = null;
        connection.PreviousTokenProtected = null;
        connection.PreviousDisplaySuffix = null;
        connection.PreviousTokenExpiresUtc = null;
        connection.UpdatedUtc = now;
        connection.EndpointVersion++;
    }

    private async Task ForgetRefusalAsync(string app)
    {
        if (await repository.FindRefusalAsync(owner.Value, app, CancellationToken.None) is { } refusal)
        {
            repository.RemoveRefusal(refusal);
        }
    }

    private McpClientAppRefusal Refusal(string app) => new() { OwnerId = owner.Value, App = app, OccurredUtc = Now() };

    private bool IsExpiryValid(DateTime? expiresUtc) => expiresUtc is not { } expires || (expires.Kind == DateTimeKind.Utc && expires > Now());

    private McpClientCall Audit(McpClientAuditKind kind, McpClientConnection connection) =>
        new() { OwnerId = connection.OwnerId, OccurredUtc = Now(), Kind = kind, ConnectionId = connection.Id, ConnectionName = connection.Name };

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
