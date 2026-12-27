// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.McpClient.Tools;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// The one rule for when a call waits for the owner. A tool set to Confirm always does. A connection that reaches outside also does so
/// once the run carries foreign content, whatever the tool says about only reading: its arguments may carry that content away. The one
/// exception is a call that can carry nothing: an Allowed tool that only reads, takes no input and is called without any. A switch that
/// is not known counts as reaching outside.
/// </summary>
internal static class McpClientConfirmRule
{
    /// <param name="tool">The accepted tool</param>
    /// <param name="reachesOutside">The owner's switch of the connection</param>
    /// <param name="foreignContent">Whether the run carries foreign content</param>
    /// <param name="hasArguments">Whether the call brings any argument</param>
    /// <returns>Null when the call runs at once</returns>
    internal static McpClientConfirmReason? ReasonFor(McpClientTool tool, bool? reachesOutside, bool foreignContent, bool hasArguments) =>
        foreignContent && (reachesOutside ?? true) && (hasArguments || !CarriesNothing(tool)) ? McpClientConfirmReason.ForeignContentOutward
        : tool.Policy == McpClientToolPolicy.Confirm ? McpClientConfirmReason.ToolPolicy
        : null;

    private static bool CarriesNothing(McpClientTool tool) =>
        tool.Policy == McpClientToolPolicy.Allowed
        && tool.AcceptedReadOnlyHint == true
        && McpClientToolStates.MayBeAllowed(tool)
        && McpClientToolInput.TakesNone(tool.AcceptedInputSchema);
}
