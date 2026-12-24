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
/// the fixed list to "ask", those of <see cref="KcMcpClientAppPartner.AllowedTools"/> that only read to "allowed", and never any other tool.
/// "Allowed" comes from the yes of that one moment alone: nothing later sets it, neither an update of the list nor a tool accepted
/// afterwards. Pairing again changes the secret only and leaves the owner's
/// switches and tool decisions; at a new address "allowed" becomes "ask" again. Only a server with the partner's name gets its tools
/// accepted. A connection the owner made, or whose token or address the owner changed, is left alone; a deleted one comes back only after
/// a new yes. When the other app does not run yet, <see cref="AcceptToolsAsync"/> does the rest later.
/// </summary>
/// <param name="repository">The area's store</param>
/// <param name="owner">The current owner; has to answer without a request</param>
/// <param name="connections">Stores the connection</param>
/// <param name="tools">Asks for the tools and accepts them</param>
/// <param name="renewals">Changes the secret</param>
/// <param name="options">The partners</param>
/// <param name="time">The clock</param>
public sealed class McpClientSetupService(
    IMcpClientRepository repository, ICurrentOwnerId owner, McpClientConnectionService connections, McpClientToolService tools,
    McpClientTokenRenewalService renewals, IOptions<CogiArtCommonOptions> options, TimeProvider time)
{
    /// <summary>How long before its end a secret is renewed.</summary>
    public const int RenewalLeadDays = 30;

    public bool Knows(string app) => Partner(app) is not null;

    /// <param name="app">The partner's key</param>
    /// <param name="baseUrl">The address of its MCP server; the address rule applies as for the owner</param>
    /// <param name="secret">The secret as the other app gave it out</param>
    /// <param name="again">The user gave a new yes after a no</param>
    /// <param name="cancellationToken">Ends the question to the other app early; what is stored by then stays</param>
    public async Task<McpClientSetupResult> PairAsync(
        string app, string baseUrl, McpTokenRenewal secret, bool again, CancellationToken cancellationToken)
    {
        if (Partner(app) is not { } partner)
        {
            return new(McpClientSetupOutcome.UnknownApp);
        }

        var stored = await connections.SetUpAsync(partner.App, partner.Name, baseUrl, secret, again, cancellationToken);
        if (stored.Outcome != McpClientConnectionOutcome.Saved)
        {
            return stored.Outcome switch
            {
                McpClientConnectionOutcome.KeyTaken => new(McpClientSetupOutcome.OwnersOwn),
                McpClientConnectionOutcome.ConsentNeeded => new(McpClientSetupOutcome.ConsentNeeded),
                _ => new(McpClientSetupOutcome.Refused, stored.Outcome),
            };
        }

        return await AcceptAsync(partner, pairing: true, cancellationToken);
    }

    /// <summary>Asks the other app for its tools and sets those of the fixed list nobody accepted yet to "ask".</summary>
    /// <param name="app">The partner's key</param>
    /// <param name="cancellationToken">Ends the question to the other app early</param>
    public async Task<McpClientSetupResult> AcceptToolsAsync(string app, CancellationToken cancellationToken) =>
        Partner(app) is { } partner ? await AcceptAsync(partner, pairing: false, cancellationToken) : new(McpClientSetupOutcome.UnknownApp);

    /// <summary>
    /// Decides an open renewal first, then asks the other app: renewing is due from <see cref="RenewalLeadDays"/> days before the end, when
    /// the end is unknown, and at once when the app refuses the secret.
    /// </summary>
    /// <param name="app">The partner's key</param>
    /// <param name="cancellationToken">Ends the question to the other app early</param>
    public async Task<McpClientRenewalNeed> CheckRenewalAsync(string app, CancellationToken cancellationToken)
    {
        if (!Knows(app))
        {
            return McpClientRenewalNeed.UnknownApp;
        }

        if (await FindAsync(app, cancellationToken) is not { } connection)
        {
            return McpClientRenewalNeed.NotPaired;
        }

        if (connection.SetupTokenId is null)
        {
            return McpClientRenewalNeed.OwnersOwn;
        }

        if (!connection.Enabled)
        {
            return McpClientRenewalNeed.SwitchedOff;
        }

        switch (await renewals.SettleAsync(connection.Id, cancellationToken))
        {
            case McpClientTokenRenewalOutcome.Unconfirmed:
                return McpClientRenewalNeed.Undecided;
            case McpClientTokenRenewalOutcome.BothRefused:
                return McpClientRenewalNeed.Due;
        }

        var status = (await tools.TestAsync(connection.Id, cancellationToken))?.Status;
        if (status is McpClientConnectionStatus.Unauthorized or McpClientConnectionStatus.TokenUnreadable)
        {
            return McpClientRenewalNeed.Due;
        }

        if (connection.TokenExpiresUtc is { } expires && expires > time.GetUtcNow().UtcDateTime.AddDays(RenewalLeadDays))
        {
            return McpClientRenewalNeed.NotDue;
        }

        return status == McpClientConnectionStatus.Ok ? McpClientRenewalNeed.Due : McpClientRenewalNeed.NotAnswering;
    }

    /// <param name="app">The partner's key</param>
    /// <param name="secret">The renewed secret, or null when the other app gave none; that is remembered as a failure for the owner</param>
    /// <param name="cancellationToken">Ends the question to the other app early; what is stored by then stays</param>
    /// <returns>What became of it; null when there was no secret</returns>
    public async Task<McpClientTokenRenewalOutcome?> RenewAsync(string app, McpTokenRenewal? secret, CancellationToken cancellationToken)
    {
        if (!Knows(app) || await FindAsync(app, cancellationToken) is not { } connection)
        {
            return McpClientTokenRenewalOutcome.NotFound;
        }

        if (connection.SetupTokenId is null)
        {
            return McpClientTokenRenewalOutcome.OwnersOwn;
        }

        if (!connection.Enabled)
        {
            return McpClientTokenRenewalOutcome.SwitchedOff;
        }

        if (secret is not null)
        {
            return await renewals.RenewAsync(connection.Id, secret, cancellationToken);
        }

        await renewals.NoteFailureAsync(connection.Id, cancellationToken);
        return null;
    }

    /// <summary>Whether the owner's no to this app stands.</summary>
    /// <param name="app">The partner's key</param>
    /// <param name="cancellationToken">Ends the read early</param>
    public async Task<bool> RefusedAsync(string app, CancellationToken cancellationToken) =>
        await repository.FindRefusalAsync(owner.Value, app, cancellationToken) is not null;

    /// <param name="app">The partner's key</param>
    /// <param name="cancellationToken">Ends the read early</param>
    /// <returns>The connection without a secret; null when there is none</returns>
    public async Task<McpClientSetupStatus?> StatusAsync(string app, CancellationToken cancellationToken) =>
        await FindAsync(app, cancellationToken) is { } connection
            ? new McpClientSetupStatus(
                connection.SetupTokenId, connection.Enabled, connection.DisplaySuffix, connection.EarliestTokenEndUtc, connection.TokenRenewedUtc,
                connection.TokenRenewalFailedUtc, connection.KeptTokenProtected is not null, connection.LastStatus)
            : null;

    /// <summary>
    /// Asks the other app for its tools and returns those of the fixed list it changed since they were accepted. They stay off until a
    /// person accepts them (<see cref="AcceptChangedAsync"/>): their text is the other app's.
    /// </summary>
    /// <param name="app">The partner's key</param>
    /// <param name="cancellationToken">Ends the question to the other app early</param>
    public async Task<McpClientToolChanges> ChangesAsync(string app, CancellationToken cancellationToken)
    {
        var (partner, connection, problem) = await OpenAsync(app, cancellationToken);
        if (problem is not null)
        {
            return new(problem, []);
        }

        var answer = await tools.RefreshAsync(connection!.Id, cancellationToken);
        if (answer is not { Status: McpClientConnectionStatus.Ok, Tools: { } listed })
        {
            return new(new(McpClientSetupOutcome.NotAnswered, Status: answer?.Status), []);
        }

        if (!IsPartnerServer(partner!, connection))
        {
            return new(new(McpClientSetupOutcome.ServerChanged), []);
        }

        var changed = listed.Where(tool => tool.State == McpClientToolState.Changed && partner!.Tools.Contains(tool.Name, StringComparer.Ordinal)).ToList();
        return new(new(changed.Count == 0 ? McpClientSetupOutcome.Ready : McpClientSetupOutcome.ToolsOpen), changed);
    }

    /// <summary>Accepts a changed tool of the fixed list exactly as it was shown and sets it to "ask", never to "allowed"; one that is off stays off.</summary>
    /// <param name="app">The partner's key</param>
    /// <param name="tool">The tool's exact name</param>
    /// <param name="fingerprint">The fingerprint shown with the change</param>
    /// <param name="cancellationToken">Ends the read early</param>
    public async Task<McpClientSetupResult> AcceptChangedAsync(string app, string tool, string fingerprint, CancellationToken cancellationToken)
    {
        var (partner, connection, problem) = await OpenAsync(app, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        if (!partner!.Tools.Contains(tool, StringComparer.Ordinal))
        {
            return new(McpClientSetupOutcome.ToolNotListed);
        }

        if (!IsPartnerServer(partner, connection!))
        {
            return new(McpClientSetupOutcome.ServerChanged);
        }

        var known = (await tools.ToolsAsync(connection!.Id, cancellationToken))?.SingleOrDefault(row => string.Equals(row.Name, tool, StringComparison.Ordinal));
        return known?.State == McpClientToolState.Changed
            && await tools.AcceptShownAsync(known.Id, fingerprint) == McpClientPolicyOutcome.Saved
                ? new(known.Policy == McpClientToolPolicy.Off ? McpClientSetupOutcome.AcceptedOff : McpClientSetupOutcome.Ready)
                : new(McpClientSetupOutcome.ToolNotAsShown);
    }

    public override string ToString() => nameof(McpClientSetupService);

    private async Task<McpClientSetupResult> AcceptAsync(KcMcpClientAppPartner partner, bool pairing, CancellationToken cancellationToken)
    {
        if (await FindAsync(partner.App, cancellationToken) is not { } connection)
        {
            return new(McpClientSetupOutcome.NotPaired);
        }

        if (connection.SetupTokenId is null)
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

        if (!string.Equals(partner.ServerName, answer.ServerName, StringComparison.Ordinal)
            || (!first && !string.Equals(connection.AcceptedServerName, answer.ServerName, StringComparison.Ordinal)))
        {
            return new(McpClientSetupOutcome.ServerChanged);
        }

        var open = new List<string>();
        var acceptedOne = false;
        foreach (var name in partner.Tools)
        {
            var tool = listed.SingleOrDefault(tool => string.Equals(tool.Name, name, StringComparison.Ordinal));
            if (tool?.State == McpClientToolState.Accepted)
            {
                continue;
            }

            if (tool?.State != McpClientToolState.New || (pairing && !first)
                || await tools.SetPolicyAsync(tool.Id, FirstPolicy(partner, tool, pairing), tool.SeenFingerprint) != McpClientPolicyOutcome.Saved)
            {
                open.Add(name);
                continue;
            }

            acceptedOne = true;
        }

        // Together with the first accepted tool: from then on the switch is the owner's.
        if (first && acceptedOne && partner.StaysInside)
        {
            await connections.StayInsideAsync(connection.Id);
        }

        return open.Count == 0 ? new(McpClientSetupOutcome.Ready) : new(McpClientSetupOutcome.ToolsOpen, OpenTools: open);
    }

    private static McpClientToolPolicy FirstPolicy(KcMcpClientAppPartner partner, McpClientToolSummary tool, bool pairing) =>
        pairing && tool.MayBeAllowed && partner.AllowedTools?.Contains(tool.Name, StringComparer.Ordinal) == true
            ? McpClientToolPolicy.Allowed
            : McpClientToolPolicy.Confirm;

    private static bool IsPartnerServer(KcMcpClientAppPartner partner, McpClientConnection connection) =>
        string.Equals(partner.ServerName, connection.ServerName, StringComparison.Ordinal) && !McpClientToolStates.ServerChanged(connection);

    private async Task<(KcMcpClientAppPartner? Partner, McpClientConnection? Connection, McpClientSetupResult? Problem)> OpenAsync(
        string app, CancellationToken cancellationToken)
    {
        if (Partner(app) is not { } partner)
        {
            return (null, null, new(McpClientSetupOutcome.UnknownApp));
        }

        return await FindAsync(app, cancellationToken) switch
        {
            null => (partner, null, new(McpClientSetupOutcome.NotPaired)),
            { SetupTokenId: null } => (partner, null, new(McpClientSetupOutcome.OwnersOwn)),
            { Enabled: false } => (partner, null, new(McpClientSetupOutcome.SwitchedOff)),
            { } connection => (partner, connection, null),
        };
    }

    private async Task<McpClientConnection?> FindAsync(string app, CancellationToken cancellationToken)
    {
        var connection = (await repository.ListAsync(owner.Value, cancellationToken)).SingleOrDefault(row => row.Key == app);
        return connection?.SetupTokenId is not null && await RefusedAsync(app, cancellationToken) ? null : connection;
    }

    private KcMcpClientAppPartner? Partner(string app) =>
        options.Value.McpClient.AppPartners.FirstOrDefault(partner => string.Equals(partner.App, app, StringComparison.Ordinal));
}
