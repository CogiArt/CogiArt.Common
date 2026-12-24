// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Run;

namespace CogiArt.Common.Api.McpClient;

/// <summary>
/// The McpClient area for the app's orchestration loop (scoped, the current owner): the catalogue of tools that may run, and the runs
/// that call them.
/// </summary>
public interface IKcMcpClientService
{
    /// <summary>The owner's tools that may run now (accepted snapshot, effective policy not Off) and the state of every connection.</summary>
    Task<McpClientCatalog> GetCatalogAsync(McpClientCatalogMode mode, CancellationToken cancellationToken);

    /// <summary>A new run for one owner request.</summary>
    /// <param name="foreignContent">Whether the conversation this run belongs to already holds content that is not the owner's own words
    /// (pasted, remembered, or from a tool in an earlier run). An app that cannot tell says true.</param>
    McpClientRun BeginRun(bool foreignContent);

    /// <summary>A run begun earlier by the same owner, or null when unknown, expired or another owner's.</summary>
    McpClientRun? FindRun(Guid runId);
}
