// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.McpClient.Store;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.McpClient.Service;

/// <summary>
/// For after a restore, when old rows count again: takes the secret of every connection a setup made and writes the owner's no to every
/// partner without a connection of the owner's own, so only a new yes connects again. Name, switches and tool decisions stay. Registered
/// also while the area is off, or the secrets would count again when it is switched on.
/// </summary>
/// <param name="repository">The area's store</param>
/// <param name="owner">The current owner; has to answer without a request</param>
/// <param name="options">The partners</param>
/// <param name="time">The clock</param>
public sealed class McpClientSeparation(
    IMcpClientRepository repository, ICurrentOwnerId owner, IOptions<CogiArtCommonOptions> options, TimeProvider time)
{
    /// <param name="cancellationToken">Ends the read early</param>
    /// <returns>How many connections lost their secret</returns>
    public Task<int> SeparateAllAsync(CancellationToken cancellationToken) => SeparateAsync(null, cancellationToken);

    /// <summary>The same for one partner, after the owner said no to it.</summary>
    /// <param name="app">The partner's key; null for every partner and every connection a setup made</param>
    /// <param name="cancellationToken">Ends the read early</param>
    /// <returns>How many connections lost their secret</returns>
    public async Task<int> SeparateAsync(string? app, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var connections = (await repository.ListAsync(owner.Value, cancellationToken)).Where(connection => app is null || connection.Key == app).ToList();
        var separated = connections.Where(connection => connection.SetupTokenId is not null).ToList();
        var apps = options.Value.McpClient.AppPartners.Select(partner => partner.App).Where(partner => app is null || partner == app)
            .Except(connections.Select(connection => connection.Key), StringComparer.Ordinal)
            .Concat(separated.Select(connection => connection.Key));
        foreach (var refused in apps)
        {
            if (await repository.FindRefusalAsync(owner.Value, refused, cancellationToken) is null)
            {
                repository.AddRefusal(new McpClientAppRefusal { OwnerId = owner.Value, App = refused, OccurredUtc = now });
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
            connection.UpdatedUtc = now;
            connection.EndpointVersion++;
            repository.AddAudit(new McpClientCall
            {
                OwnerId = connection.OwnerId, OccurredUtc = now, Kind = McpClientAuditKind.ConnectionSeparated, ConnectionId = connection.Id,
                ConnectionName = connection.Name,
            });
        }

        await repository.SaveAsync();
        return separated.Count;
    }

    public bool Knows(string app) => options.Value.McpClient.AppPartners.Any(partner => partner.App == app);

    public override string ToString() => nameof(McpClientSeparation);
}
