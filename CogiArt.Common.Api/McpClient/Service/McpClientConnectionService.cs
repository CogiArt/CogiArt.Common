// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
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

    public async Task<McpClientConnectionResult> AddAsync(
        string? key, string? name, string? baseUrl, string? token, bool? reachesOutside = null, DateTime? tokenExpiresUtc = null)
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

    public async Task<McpClientConnectionResult> ChangeEndpointAsync(Guid id, string? baseUrl, string? token, DateTime? tokenExpiresUtc = null)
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

        var now = Now();
        SetToken(connection, token!, tokenExpiresUtc, now);
        connection.BaseUrl = normalized!;
        connection.ServerName = null;
        connection.ServerVersion = null;
        connection.AcceptedServerName = null;
        connection.AcceptedServerVersion = null;
        connection.ProtocolVersion = null;
        connection.ScopesSeen = null;
        connection.ReachesOutside = true;
        connection.LastCheckedUtc = null;
        connection.LastStatus = McpClientConnectionStatus.NeverChecked;
        var tools = await repository.ToolsAsync(id, CancellationToken.None);
        foreach (var tool in tools)
        {
            Forget(tool);
        }

        repository.AddAudit(Audit(McpClientAuditKind.EndpointChanged, connection));
        await repository.SaveAsync();
        return new(McpClientConnectionOutcome.Saved, Summary(connection, tools));
    }

    public async Task<McpClientConnectionResult> ReplaceTokenAsync(Guid id, string? token, DateTime? tokenExpiresUtc = null)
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

        SetToken(connection, token!, tokenExpiresUtc, Now());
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
        return await repository.DeleteAsync(owner.Value, id, audit);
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
            connection.LastStatus, counts, connection.ReachesOutside ?? true, connection.TokenExpiresUtc);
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

    private void SetToken(McpClientConnection connection, string token, DateTime? expiresUtc, DateTime now)
    {
        connection.TokenProtected = protector.Protect(token);
        connection.DisplaySuffix = McpClientInputRules.DisplaySuffix(token);
        connection.TokenSetUtc = now;
        connection.TokenExpiresUtc = expiresUtc;
        connection.RemoteTokenId = null;
        connection.TokenRenewedUtc = null;
        connection.PreviousTokenProtected = null;
        connection.PreviousDisplaySuffix = null;
        connection.PreviousTokenExpiresUtc = null;
        connection.UpdatedUtc = now;
        connection.EndpointVersion++;
    }

    private bool IsExpiryValid(DateTime? expiresUtc) => expiresUtc is not { } expires || (expires.Kind == DateTimeKind.Utc && expires > Now());

    private McpClientCall Audit(McpClientAuditKind kind, McpClientConnection connection) =>
        new() { OwnerId = connection.OwnerId, OccurredUtc = Now(), Kind = kind, ConnectionId = connection.Id, ConnectionName = connection.Name };

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
