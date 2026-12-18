// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.McpClient.Store;

/// <summary>
/// The store of the McpClient area: connections of an owner, their tools and the audit. Every read of a connection is limited to the
/// given owner, so another owner's id is the same as an unknown one. An app may register its own implementation before
/// <c>AddKlacksCommon</c>.
/// </summary>
public interface IMcpClientRepository
{
    Task<McpClientConnection?> FindAsync(int ownerId, Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<McpClientConnection>> ListAsync(int ownerId, CancellationToken cancellationToken);

    Task<McpClientAddOutcome> AddAsync(McpClientConnection connection, int maxConnections, McpClientCall audit);

    Task<bool> DeleteAsync(int ownerId, Guid id, McpClientCall audit);

    Task<IReadOnlyList<McpClientTool>> ToolsAsync(Guid connectionId, CancellationToken cancellationToken);

    Task<McpClientTool?> FindToolAsync(int ownerId, Guid toolId, CancellationToken cancellationToken);

    void AddTool(McpClientTool tool);

    void AddAudit(McpClientCall audit);

    Task SaveAsync();

    Task<IReadOnlyList<McpClientCall>> AuditAsync(int ownerId, Guid? connectionId, int page, int pageSize, CancellationToken cancellationToken);

    Task<int> CountAuditAsync(int ownerId, Guid? connectionId, CancellationToken cancellationToken);

    Task<int> DeleteAuditBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken);
}
