// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.McpClient.Tools;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.McpClient.Service;

/// <summary>
/// The setup's side of a connection to an app of <see cref="KcMcpClientOptions.AppPartners"/>. Pairing stores the address and the secret
/// the other app issued, tied to that token (<see cref="McpClientConnection.RemoteTokenId"/>), and at the first pairing sets the tools of
/// the fixed list to "ask", never to "allowed" and never any other tool. Pairing again changes the secret only and leaves the owner's
/// switches and tool decisions; a new address starts over like one the owner enters. A connection the owner made, or whose token or
/// address the owner changed, is left alone. When the other app does not run yet, <see cref="AcceptToolsAsync"/> does the rest later.
/// </summary>
/// <param name="repository">The area's store</param>
/// <param name="owner">The current owner; has to answer without a request</param>
/// <param name="connections">Stores the connection</param>
/// <param name="tools">Asks for the tools and accepts them</param>
/// <param name="options">The partners</param>
public sealed class McpClientSetupService(
    IMcpClientRepository repository, ICurrentOwnerId owner, McpClientConnectionService connections, McpClientToolService tools,
    IOptions<CogiArtCommonOptions> options)
{
    public bool Knows(string app) => Partner(app) is not null;

    /// <param name="app">The partner's key</param>
    /// <param name="baseUrl">The address of its MCP server; the address rule applies as for the owner</param>
    /// <param name="secret">The secret as the other app gave it out</param>
    /// <param name="cancellationToken">Ends the question to the other app early; what is stored by then stays</param>
    public async Task<McpClientSetupResult> PairAsync(string app, string baseUrl, McpTokenRenewal secret, CancellationToken cancellationToken)
    {
        if (Partner(app) is not { } partner)
        {
            return new(McpClientSetupOutcome.UnknownApp);
        }

        var stored = await connections.SetUpAsync(partner.App, partner.Name, baseUrl, secret, cancellationToken);
        if (stored.Outcome != McpClientConnectionOutcome.Saved)
        {
            return stored.Outcome == McpClientConnectionOutcome.KeyTaken
                ? new(McpClientSetupOutcome.OwnersOwn)
                : new(McpClientSetupOutcome.Refused, stored.Outcome);
        }

        return await AcceptAsync(partner, onlyFirst: true, cancellationToken);
    }

    /// <summary>Asks the other app for its tools and sets those of the fixed list nobody accepted yet to "ask".</summary>
    /// <param name="app">The partner's key</param>
    /// <param name="cancellationToken">Ends the question to the other app early</param>
    public async Task<McpClientSetupResult> AcceptToolsAsync(string app, CancellationToken cancellationToken) =>
        Partner(app) is { } partner ? await AcceptAsync(partner, onlyFirst: false, cancellationToken) : new(McpClientSetupOutcome.UnknownApp);

    public override string ToString() => nameof(McpClientSetupService);

    private async Task<McpClientSetupResult> AcceptAsync(KcMcpClientAppPartner partner, bool onlyFirst, CancellationToken cancellationToken)
    {
        var connection = (await repository.ListAsync(owner.Value, cancellationToken)).SingleOrDefault(row => row.Key == partner.App);
        if (connection is null)
        {
            return new(McpClientSetupOutcome.NotPaired);
        }

        if (connection.RemoteTokenId is null)
        {
            return new(McpClientSetupOutcome.OwnersOwn);
        }

        if (!connection.Enabled)
        {
            return new(McpClientSetupOutcome.SwitchedOff);
        }

        var first = connection.AcceptedServerName is null;
        var answer = await tools.RefreshAsync(connection.Id, cancellationToken);
        if (answer is not { Status: McpClientConnectionStatus.Ok, Tools: { } listed })
        {
            return new(McpClientSetupOutcome.NotAnswered, Status: answer?.Status);
        }

        if (!first && !string.Equals(connection.AcceptedServerName, answer.ServerName, StringComparison.Ordinal))
        {
            return new(McpClientSetupOutcome.ServerChanged);
        }

        var open = new List<string>();
        foreach (var name in partner.Tools)
        {
            var tool = listed.SingleOrDefault(tool => string.Equals(tool.Name, name, StringComparison.Ordinal));
            if (tool?.State == McpClientToolState.Accepted)
            {
                continue;
            }

            if (tool?.State != McpClientToolState.New || (onlyFirst && !first)
                || await tools.SetPolicyAsync(tool.Id, McpClientToolPolicy.Confirm, tool.SeenFingerprint) != McpClientPolicyOutcome.Saved)
            {
                open.Add(name);
            }
        }

        return open.Count == 0 ? new(McpClientSetupOutcome.Ready) : new(McpClientSetupOutcome.ToolsOpen, OpenTools: open);
    }

    private KcMcpClientAppPartner? Partner(string app) =>
        options.Value.McpClient.AppPartners.FirstOrDefault(partner => string.Equals(partner.App, app, StringComparison.Ordinal));
}
