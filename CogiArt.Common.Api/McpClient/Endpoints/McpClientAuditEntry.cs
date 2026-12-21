// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient.Store;

namespace CogiArt.Common.Api.McpClient.Endpoints;

/// <summary>
/// One audit row as the owner's page shows it. <see cref="Outcome"/> is the name of the stored number read by its kind: a connection
/// status for a test or tool refresh, a call outcome for a call or confirmation, null for a management row.
/// </summary>
public sealed record McpClientAuditEntry(
    long Id, DateTime OccurredUtc, [property: JsonConverter(typeof(JsonStringEnumConverter<McpClientAuditKind>))] McpClientAuditKind Kind,
    Guid? ConnectionId, string ConnectionName, string? ToolName, Guid? RunId, string? Outcome,
    [property: JsonConverter(typeof(JsonStringEnumConverter<McpClientToolPolicy>))] McpClientToolPolicy? Policy, int DurationMs, int? RequestBytes,
    int? ResponseBytes, string? ArgumentsHmac, string? ResultHmac)
{
    /// <param name="row">A stored row</param>
    public static McpClientAuditEntry Of(McpClientCall row) => new(
        row.Id, row.OccurredUtc, row.Kind, row.ConnectionId, row.ConnectionName, row.ToolName, row.RunId, OutcomeName(row), row.Policy,
        row.DurationMs, row.RequestBytes, row.ResponseBytes, row.ArgumentsHmac, row.ResultHmac);

    private static string? OutcomeName(McpClientCall row) => row.Kind switch
    {
        McpClientAuditKind.Test or McpClientAuditKind.RefreshTools => ((McpClientConnectionStatus)row.Outcome).ToString(),
        McpClientAuditKind.Call or McpClientAuditKind.ConfirmationGiven or McpClientAuditKind.ConfirmationDeclined =>
            ((McpClientCallOutcome)row.Outcome).ToString(),
        _ => null,
    };
}
