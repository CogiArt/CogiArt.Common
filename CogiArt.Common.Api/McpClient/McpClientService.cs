// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.McpClient.Remote;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.McpClient.Tools;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.McpClient;

/// <summary>
/// The area's <see cref="IKcMcpClientService"/>. A refreshing catalogue lists the tools of all enabled connections at the same time
/// (each under <c>McpClient.CheckDeadlineSeconds</c>) and stores the drift one after the other (one database context), then serves only
/// the accepted snapshot of tools whose effective policy is not Off.
/// </summary>
/// <param name="repository">The area's store</param>
/// <param name="owner">The current owner</param>
/// <param name="tools">Fetches and stores tool lists</param>
/// <param name="registry">The process's runs</param>
/// <param name="protector">Opens stored tokens</param>
/// <param name="remote">The remote client</param>
/// <param name="hmac">The audit HMAC</param>
/// <param name="options">The library options</param>
/// <param name="time">The clock</param>
/// <param name="framer">Frames a result</param>
/// <param name="logger">Receives the type of an unforeseen failure, never content</param>
internal sealed class McpClientService(
    IMcpClientRepository repository, ICurrentOwnerId owner, McpClientToolService tools, McpClientTokenRenewalService renewals, McpClientRunRegistry registry,
    McpClientTokenProtector protector, RemoteMcpServerClient remote, McpClientAuditHmac hmac, IOptions<CogiArtCommonOptions> options,
    TimeProvider time, IMcpClientResultFramer framer, ILogger<McpClientService> logger) : IKcMcpClientService
{
    public async Task<McpClientCatalog> GetCatalogAsync(McpClientCatalogMode mode, CancellationToken cancellationToken)
    {
        var connections = await repository.ListAsync(owner.Value, cancellationToken);
        if (mode == McpClientCatalogMode.Refresh)
        {
            var enabled = connections.Where(connection => connection.Enabled).ToList();
            var listings = await Task.WhenAll(enabled.Select(connection => tools.FetchAsync(connection, cancellationToken)));
            for (var index = 0; index < enabled.Count; index++)
            {
                await tools.ApplyAsync(enabled[index], listings[index], cancellationToken);
            }
        }

        var descriptors = new List<McpClientToolDescriptor>();
        var states = new List<McpClientConnectionState>();
        foreach (var connection in connections)
        {
            var rows = await repository.ToolsAsync(connection.Id, cancellationToken);
            var running = rows.Where(tool => McpClientToolStates.Effective(tool, connection) != McpClientToolPolicy.Off).ToList();
            var serverChanged = McpClientToolStates.ServerChanged(connection);
            descriptors.AddRange(running.Select(tool => new McpClientToolDescriptor(
                connection.Key + McpClientToolService.KeySeparator + tool.Name, connection.Id, connection.Name, tool.Name, tool.AcceptedTitle,
                tool.AcceptedDescription ?? string.Empty, McpClientToolService.Schema(tool.AcceptedInputSchema), tool.Policy,
                tool.AcceptedReadOnlyHint == true)));
            var review = rows.Count(tool => serverChanged
                ? McpClientToolStates.Of(tool) is not (McpClientToolState.Gone or McpClientToolState.Unusable)
                : McpClientToolStates.Of(tool) is McpClientToolState.New or McpClientToolState.Changed);
            states.Add(new McpClientConnectionState(
                connection.Id, connection.Key, connection.Name, connection.Enabled, connection.LastStatus, serverChanged, running.Count, review));
        }

        return new McpClientCatalog(descriptors, states);
    }

    public McpClientRun BeginRun(bool foreignContent)
    {
        var run = Handle(registry.Begin(owner.Value, Now(), TimeSpan.FromMinutes(options.Value.McpClient.RunLifetimeMinutes)));
        if (foreignContent)
        {
            run.MarkForeignContent();
        }

        return run;
    }

    public McpClientRun? FindRun(Guid runId) => registry.Find(owner.Value, runId, Now()) is { } state ? Handle(state) : null;

    public override string ToString() => nameof(McpClientService);

    private McpClientRun Handle(McpClientRunState state) =>
        new(state, new McpClientRunContext(repository, protector, remote, hmac, options, time, tools, renewals, framer, logger));

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
