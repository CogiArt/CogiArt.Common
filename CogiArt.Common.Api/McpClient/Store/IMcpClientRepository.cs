// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Store;

/// <summary>
/// The store of the McpClient area: connections of an owner, their tools and the audit. Every read of a connection is limited to the
/// given owner, so another owner's id is the same as an unknown one. An app may register its own implementation before
/// <c>AddCogiArtCommon</c>.
/// </summary>
public interface IMcpClientRepository
{
    Task<McpClientConnection?> FindAsync(int ownerId, Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<McpClientConnection>> ListAsync(int ownerId, CancellationToken cancellationToken);

    Task<McpClientAddOutcome> AddAsync(McpClientConnection connection, int maxConnections, params McpClientCall[] audits);

    /// <summary>Deletes the connection and writes the audit row and, when given, the owner's no to its app; one transaction.</summary>
    Task<bool> DeleteAsync(int ownerId, Guid id, McpClientCall audit, McpClientAppRefusal? refusal);

    /// <summary>False for a restored database from before the connections a setup makes, until the app's migration ran.</summary>
    Task<bool> KnowsSetupConnectionsAsync(CancellationToken cancellationToken);

    /// <summary>The owner's no to an app; null when none stands. Removed or added ones are written by the next save.</summary>
    Task<McpClientAppRefusal?> FindRefusalAsync(int ownerId, string app, CancellationToken cancellationToken);

    void AddRefusal(McpClientAppRefusal refusal);

    void RemoveRefusal(McpClientAppRefusal refusal);

    Task<IReadOnlyList<McpClientTool>> ToolsAsync(Guid connectionId, CancellationToken cancellationToken);

    Task<McpClientTool?> FindToolAsync(int ownerId, Guid toolId, CancellationToken cancellationToken);

    /// <summary>A connection by key and its tool by name, as stored now (not tracked, so a change by another request is seen).</summary>
    Task<McpClientResolvedTool> ResolveAsync(int ownerId, string key, string toolName, CancellationToken cancellationToken);

    /// <summary>A tool by id and its connection, as stored now (not tracked); both null for another owner's tool.</summary>
    Task<McpClientResolvedTool> ResolveAsync(int ownerId, Guid toolId, CancellationToken cancellationToken);

    /// <summary>The protected tokens of every connection of the owner, as stored now; also one kept beside a renewed secret.</summary>
    Task<IReadOnlyList<string>> ProtectedTokensAsync(int ownerId, CancellationToken cancellationToken);

    void AddTool(McpClientTool tool);

    void AddAudit(McpClientCall audit);

    Task SaveAsync();

    /// <summary>
    /// After a save failed because the connection's address or token changed meanwhile: drops the unsaved changes of this connection, its
    /// tools and the new audit rows, and reloads the connection as stored.
    /// </summary>
    Task DiscardAsync(McpClientConnection connection);

    Task<IReadOnlyList<McpClientCall>> AuditAsync(int ownerId, Guid? connectionId, int page, int pageSize, CancellationToken cancellationToken);

    Task<int> CountAuditAsync(int ownerId, Guid? connectionId, CancellationToken cancellationToken);

    Task<int> DeleteAuditBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken);
}
