// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Store;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// The one rule for when a call waits for the owner. A tool set to Confirm always does. A connection that reaches outside also does so
/// once the run carries foreign content, whatever the tool says about only reading: its arguments may carry that content away. A switch
/// that is not known counts as reaching outside.
/// </summary>
internal static class McpClientConfirmRule
{
    /// <returns>Null when the call runs at once</returns>
    internal static McpClientConfirmReason? ReasonFor(McpClientToolPolicy policy, bool? reachesOutside, bool foreignContent) =>
        foreignContent && (reachesOutside ?? true) ? McpClientConfirmReason.ForeignContentOutward
        : policy == McpClientToolPolicy.Confirm ? McpClientConfirmReason.ToolPolicy
        : null;
}
