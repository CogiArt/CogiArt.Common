// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Text;
using CogiArt.Common.Api.McpClient.Address;
using CogiArt.Common.Api.McpClient.Remote;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;

namespace CogiArt.Common.Api.McpClient.Tools;

/// <summary>
/// The owner's test, tool refresh and tool policies. A test opens the connection and stores what the server said about itself; a refresh
/// also stores the listed tools: a new name is a new tool (state New, policy Off), a known tool keeps its acceptance only while its
/// fingerprint is unchanged (otherwise it is Changed and runs no more), a tool the server no longer lists is Gone; more tools than
/// <c>McpClient.MaxToolsPerConnection</c> store nothing (TooManyTools). A tool whose key would not be a usable tool name, whose description
/// or schema is too long, whose server sent no name (nothing to bind an acceptance to), or whose description cannot be read (a schema
/// with a duplicate key, for one: <c>JsonObject</c> refuses those) is Unusable; the other tools of the listing are stored as usual. Setting Confirm or Allowed accepts exactly the fingerprint the owner looked at (409 when it changed
/// meanwhile), Allowed only for a tool whose hints say it only reads and destroys nothing; accepting under a new server name first
/// forgets every other acceptance of the connection. Every step writes an audit row without any secret. When the connection's address or
/// token changed while a test, refresh or acceptance ran (its <c>EndpointVersion</c> moved), nothing of it is stored and the connection
/// is reloaded as stored; an acceptance then answers ToolChangedMeanwhile.
/// </summary>
/// <param name="repository">The area's store</param>
/// <param name="owner">The current owner</param>
/// <param name="protector">Opens the stored token</param>
/// <param name="remote">The remote client</param>
/// <param name="options">The library options</param>
/// <param name="time">The clock</param>
public sealed partial class McpClientToolService(
    IMcpClientRepository repository, ICurrentOwnerId owner, McpClientTokenProtector protector, RemoteMcpServerClient remote,
    IOptions<CogiArtCommonOptions> options, TimeProvider time)
{
    public const string KeySeparator = "__";
    private const int MaxToolKeyLength = 64;
    private const string EmptySchema = "{}";

    public async Task<McpClientCheckResult?> TestAsync(Guid connectionId, CancellationToken cancellationToken)
    {
        if (await repository.FindAsync(owner.Value, connectionId, cancellationToken) is not { } connection)
        {
            return null;
        }

        var token = protector.TryUnprotect(connection.TokenProtected);
        var result = token is null
            ? Unreadable<McpClientServerInfo>()
            : await remote.TestAsync(connection.BaseUrl, token, Settings.CheckDeadlineSeconds, cancellationToken);
        var status = Store(connection, result.Value, result.Failure);
        repository.AddAudit(Audit(McpClientAuditKind.Test, connection, status, result.DurationMs));
        if (!await SavedAsync(connection))
        {
            status = connection.LastStatus;
        }

        return new McpClientCheckResult(status, connection.ServerName, connection.ServerVersion, connection.ProtocolVersion, result.DurationMs);
    }

    public async Task<McpClientCheckResult?> RefreshAsync(Guid connectionId, CancellationToken cancellationToken)
    {
        if (await repository.FindAsync(owner.Value, connectionId, cancellationToken) is not { } connection)
        {
            return null;
        }

        var (status, durationMs) = await RefreshAsync(connection, cancellationToken);
        var tools = await repository.ToolsAsync(connection.Id, cancellationToken);
        return new McpClientCheckResult(
            status, connection.ServerName, connection.ServerVersion, connection.ProtocolVersion, durationMs,
            tools.Select(tool => Listed(tool, connection)).ToList());
    }

    /// <summary>Refreshes one connection's tools and writes its audit row.</summary>
    public async Task<(McpClientConnectionStatus Status, int DurationMs)> RefreshAsync(McpClientConnection connection, CancellationToken cancellationToken) =>
        await ApplyAsync(connection, await FetchAsync(connection, cancellationToken), cancellationToken);

    /// <summary>Lists one connection's tools without touching the store (safe to run for several connections at once).</summary>
    public Task<McpClientRemoteResult<McpClientListing>> FetchAsync(McpClientConnection connection, CancellationToken cancellationToken) =>
        protector.TryUnprotect(connection.TokenProtected) is { } token
            ? remote.ListAsync(connection.BaseUrl, token, Settings.MaxToolsPerConnection, Settings.CheckDeadlineSeconds, cancellationToken)
            : Task.FromResult(Unreadable<McpClientListing>());

    /// <summary>Stores a listing fetched by <see cref="FetchAsync"/> and writes the refresh's audit row.</summary>
    public async Task<(McpClientConnectionStatus Status, int DurationMs)> ApplyAsync(
        McpClientConnection connection, McpClientRemoteResult<McpClientListing> result, CancellationToken cancellationToken)
    {
        var status = Store(connection, result.Value?.Server, result.Failure);
        if (result.Value is { } listing && status == McpClientConnectionStatus.Ok)
        {
            if (listing.Tools.Count > Settings.MaxToolsPerConnection)
            {
                status = McpClientConnectionStatus.TooManyTools;
                connection.LastStatus = status;
            }
            else
            {
                await StoreToolsAsync(connection, listing.Tools, cancellationToken);
            }
        }

        repository.AddAudit(Audit(McpClientAuditKind.RefreshTools, connection, status, result.DurationMs));
        return await SavedAsync(connection) ? (status, result.DurationMs) : (connection.LastStatus, result.DurationMs);
    }

    public async Task<IReadOnlyList<McpClientToolSummary>?> ToolsAsync(Guid connectionId, CancellationToken cancellationToken)
    {
        if (await repository.FindAsync(owner.Value, connectionId, cancellationToken) is not { } connection)
        {
            return null;
        }

        return (await repository.ToolsAsync(connection.Id, cancellationToken)).Select(tool => Listed(tool, connection)).ToList();
    }

    public Task<McpClientPolicyOutcome> SetPolicyAsync(Guid toolId, McpClientToolPolicy policy, string? fingerprint) =>
        SetPolicyAsync(toolId, policy, fingerprint, keepOff: false);

    /// <summary>Accepts a tool as it was shown and sets it to "ask"; one that is off stays off.</summary>
    internal Task<McpClientPolicyOutcome> AcceptShownAsync(Guid toolId, string? fingerprint) =>
        SetPolicyAsync(toolId, McpClientToolPolicy.Confirm, fingerprint, keepOff: true);

    private async Task<McpClientPolicyOutcome> SetPolicyAsync(Guid toolId, McpClientToolPolicy policy, string? fingerprint, bool keepOff)
    {
        var none = CancellationToken.None;
        if (await repository.FindToolAsync(owner.Value, toolId, none) is not { } tool
            || await repository.FindAsync(owner.Value, tool.ConnectionId, none) is not { } connection)
        {
            return McpClientPolicyOutcome.NotFound;
        }

        if (policy != McpClientToolPolicy.Off)
        {
            if (McpClientToolStates.Of(tool) is McpClientToolState.Gone or McpClientToolState.Unusable)
            {
                return McpClientPolicyOutcome.ToolNotAcceptable;
            }

            if (!string.Equals(fingerprint, tool.SeenFingerprint, StringComparison.Ordinal))
            {
                return McpClientPolicyOutcome.ToolChangedMeanwhile;
            }

            if (policy == McpClientToolPolicy.Allowed && !McpClientToolStates.MayBeAllowed(tool))
            {
                return McpClientPolicyOutcome.PolicyNotAllowed;
            }

            await AcceptAsync(tool, connection);
            policy = keepOff && tool.Policy == McpClientToolPolicy.Off ? McpClientToolPolicy.Off : policy;
        }

        tool.Policy = policy;
        repository.AddAudit(new McpClientCall
        {
            OwnerId = connection.OwnerId, OccurredUtc = Now(), Kind = McpClientAuditKind.PolicyChanged, ConnectionId = connection.Id, ConnectionName = connection.Name,
            ToolName = tool.Name, Policy = policy,
        });
        return await SavedAsync(connection) ? McpClientPolicyOutcome.Saved : McpClientPolicyOutcome.ToolChangedMeanwhile;
    }

    public override string ToString() => nameof(McpClientToolService);

    private McpClientToolSummary Listed(McpClientTool tool, McpClientConnection connection) =>
        Summary(tool, connection) with
        {
            KnownApp = Settings.AppPartners.Any(partner => IsPartnersApp(connection, partner)),
            OnReadingList = Settings.AppPartners.Any(partner =>
                IsPartnersApp(connection, partner) && partner.AllowedTools?.Contains(tool.Name, StringComparer.Ordinal) == true),
        };

    /// <summary>
    /// The name a server gives itself is anybody's to choose, so it does not count alone: the connection also has to be the one the pairing
    /// made under the partner's key, or lead to this computer.
    /// </summary>
    private static bool IsPartnersApp(McpClientConnection connection, KcMcpClientAppPartner partner) =>
        string.Equals(partner.ServerName, connection.ServerName, StringComparison.Ordinal)
        && ((connection.SetupTokenId is not null && string.Equals(partner.App, connection.Key, StringComparison.Ordinal))
            || (Uri.TryCreate(connection.BaseUrl, UriKind.Absolute, out var address) && McpClientAddressRule.IsLoopbackHost(address.DnsSafeHost)));

    internal static McpClientToolSummary Summary(McpClientTool tool, McpClientConnection connection)
    {
        var accepted = tool.AcceptedFingerprint is null
            ? null
            : new McpClientAcceptedTool(tool.AcceptedTitle, tool.AcceptedDescription ?? string.Empty, Schema(tool.AcceptedInputSchema));
        var mayBeAllowed = McpClientToolStates.MayBeAllowed(tool);
        return new McpClientToolSummary(
            tool.Id, tool.Name, tool.Title, tool.Description, Schema(tool.InputSchema),
            new McpClientToolHints(tool.ReadOnlyHint, tool.DestructiveHint, tool.IdempotentHint, tool.OpenWorldHint), McpClientToolStates.Of(tool),
            tool.Policy, McpClientToolStates.Effective(tool, connection), mayBeAllowed ? McpClientToolPolicy.Allowed : McpClientToolPolicy.Confirm,
            mayBeAllowed, tool.SeenFingerprint, accepted, tool.UnusableReason, tool.FirstSeenUtc, tool.LastSeenUtc, tool.AcceptedUtc, tool.GoneUtc,
            tool.HadHiddenCharacters);
    }

    internal static JsonElement Schema(string? json) =>
        string.IsNullOrEmpty(json) ? default : JsonDocument.Parse(json).RootElement.Clone();

    internal static McpClientConnectionStatus StatusOf(McpClientRemoteFailure? failure) => failure switch
    {
        null => McpClientConnectionStatus.Ok,
        McpClientRemoteFailure.Unauthorized => McpClientConnectionStatus.Unauthorized,
        McpClientRemoteFailure.AddressRefused => McpClientConnectionStatus.AddressRefused,
        McpClientRemoteFailure.Redirected => McpClientConnectionStatus.Redirected,
        McpClientRemoteFailure.Timeout or McpClientRemoteFailure.Busy => McpClientConnectionStatus.Timeout,
        McpClientRemoteFailure.TooLarge => McpClientConnectionStatus.TooLarge,
        McpClientRemoteFailure.ServerError => McpClientConnectionStatus.ServerError,
        McpClientRemoteFailure.ProtocolError => McpClientConnectionStatus.ProtocolError,
        McpClientRemoteFailure.TokenUnreadable => McpClientConnectionStatus.TokenUnreadable,
        _ => McpClientConnectionStatus.Unreachable,
    };

    private KcMcpClientOptions Settings => options.Value.McpClient;

    private async Task<bool> SavedAsync(McpClientConnection connection)
    {
        try
        {
            await repository.SaveAsync();
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            await repository.DiscardAsync(connection);
            return false;
        }
    }

    private static McpClientRemoteResult<T> Unreadable<T>()
        where T : class => new(null, McpClientRemoteFailure.TokenUnreadable, 0);

    private async Task AcceptAsync(McpClientTool tool, McpClientConnection connection)
    {
        if (McpClientToolStates.ServerChanged(connection))
        {
            foreach (var other in await repository.ToolsAsync(connection.Id, CancellationToken.None))
            {
                if (other.Id != tool.Id)
                {
                    McpClientConnectionService.Forget(other);
                }
            }
        }

        tool.AcceptedFingerprint = tool.SeenFingerprint;
        tool.AcceptedTitle = tool.Title;
        tool.AcceptedDescription = tool.Description;
        tool.AcceptedInputSchema = tool.InputSchema;
        tool.AcceptedReadOnlyHint = McpClientToolStates.MayBeAllowed(tool);
        tool.AcceptedUtc = Now();
        connection.AcceptedServerName = connection.ServerName;
        connection.AcceptedServerVersion = connection.ServerVersion;
    }

    private McpClientConnectionStatus Store(McpClientConnection connection, McpClientServerInfo? server, McpClientRemoteFailure? failure)
    {
        var status = StatusOf(failure);
        connection.LastStatus = status;
        connection.LastCheckedUtc = Now();
        if (server is not null)
        {
            connection.ServerName = McpClientServerIdentity.Name(server.Name);
            connection.ServerVersion = McpClientServerIdentity.Version(server.Version);
            if (McpClientToolStates.ServerChanged(connection))
            {
                // What the owner said about the other app does not hold for another one.
                connection.ReachesOutside = true;
            }
            connection.ProtocolVersion = Clip(server.ProtocolVersion, McpClientFieldLimits.ProtocolVersionLength);
            connection.ScopesSeen = McpClientTokenScopes.Serialize(server.Scopes);
        }

        return status;
    }

    private async Task StoreToolsAsync(McpClientConnection connection, IReadOnlyList<Tool> listed, CancellationToken cancellationToken)
    {
        var now = Now();
        var known = (await repository.ToolsAsync(connection.Id, cancellationToken)).ToDictionary(tool => tool.Name, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var tool in listed.Where(tool => tool.Name is { Length: > 0 and <= McpClientFieldLimits.ToolNameLength }))
        {
            if (!seen.Add(tool.Name))
            {
                continue;
            }

            if (!known.TryGetValue(tool.Name, out var row))
            {
                row = new McpClientTool { Id = Guid.NewGuid(), ConnectionId = connection.Id, Name = tool.Name, FirstSeenUtc = now, Policy = McpClientToolPolicy.Off };
                repository.AddTool(row);
            }

            try
            {
                Seen(row, tool, connection, now);
                if (KeepsAcceptance(row, tool, connection))
                {
                    await AcceptAsync(row, connection);
                    repository.AddAudit(new McpClientCall
                    {
                        OwnerId = connection.OwnerId, OccurredUtc = now, Kind = McpClientAuditKind.ToolTextKept, ConnectionId = connection.Id,
                        ConnectionName = connection.Name, ToolName = row.Name, Policy = row.Policy,
                    });
                }
            }
            catch (Exception exception) when (exception is ArgumentException or JsonException or InvalidOperationException or FormatException)
            {
                Invalid(row, tool.Name, now);
            }
        }

        foreach (var gone in known.Values.Where(tool => !seen.Contains(tool.Name) && tool.GoneUtc is null))
        {
            gone.GoneUtc = now;
        }
    }

    /// <summary>
    /// Only the description differs from what was accepted: with the accepted text in its place the listed tool has the accepted
    /// fingerprint again. Taken only from a connection the setup made to a partner that says so (the secret and the address are still the
    /// setup's), under the partner's server name, and never for text that held characters that were taken out.
    /// </summary>
    private bool KeepsAcceptance(McpClientTool row, Tool tool, McpClientConnection connection) =>
        McpClientToolStates.Of(row) == McpClientToolState.Changed
        && row.AcceptedDescription is { } before
        && !row.HadHiddenCharacters
        && !McpClientToolStates.ServerChanged(connection)
        && connection.SetupTokenId is not null
        && Settings.AppPartners.Any(partner => partner.KeepsOnTextChange
            && string.Equals(partner.App, connection.Key, StringComparison.Ordinal)
            && string.Equals(partner.ServerName, connection.ServerName, StringComparison.Ordinal))
        && string.Equals(McpClientToolFingerprint.Of(tool, before), row.AcceptedFingerprint, StringComparison.Ordinal);

    private void Seen(McpClientTool row, Tool tool, McpClientConnection connection, DateTime now)
    {
        var connectionKey = connection.Key;
        var schema = tool.InputSchema.ValueKind == JsonValueKind.Undefined ? EmptySchema : tool.InputSchema.GetRawText();
        var description = tool.Description ?? string.Empty;
        row.Title = Clean(tool.Title, McpClientFieldLimits.ToolTitleLength, allowLineBreaks: false);
        row.Description = Clean(description, Settings.MaxToolDescriptionChars, allowLineBreaks: true) ?? string.Empty;
        row.HadHiddenCharacters = !string.Equals(row.Title ?? string.Empty, tool.Title ?? string.Empty, StringComparison.Ordinal)
            || !string.Equals(row.Description, description, StringComparison.Ordinal);
        row.InputSchema = Encoding.UTF8.GetByteCount(schema) > Settings.MaxToolSchemaBytes ? EmptySchema : schema;
        row.ReadOnlyHint = tool.Annotations?.ReadOnlyHint;
        row.DestructiveHint = tool.Annotations?.DestructiveHint;
        row.IdempotentHint = tool.Annotations?.IdempotentHint;
        row.OpenWorldHint = tool.Annotations?.OpenWorldHint;
        row.SeenFingerprint = McpClientToolFingerprint.Of(tool);
        row.LastSeenUtc = now;
        row.GoneUtc = null;
        row.UnusableReason = connection.ServerName is null
            ? McpClientToolUnusableReason.ServerUnnamed
            : !ToolKeyPattern().IsMatch(connectionKey + KeySeparator + tool.Name) || connectionKey.Length + KeySeparator.Length + tool.Name.Length > MaxToolKeyLength
            ? McpClientToolUnusableReason.NameNotUsable
            : description.Length > Settings.MaxToolDescriptionChars
                ? McpClientToolUnusableReason.DescriptionTooLong
                : Encoding.UTF8.GetByteCount(schema) > Settings.MaxToolSchemaBytes ? McpClientToolUnusableReason.SchemaTooLarge : null;
    }

    private static void Invalid(McpClientTool row, string name, DateTime now)
    {
        row.Title = null;
        row.Description = string.Empty;
        row.InputSchema = EmptySchema;
        row.ReadOnlyHint = null;
        row.DestructiveHint = null;
        row.IdempotentHint = null;
        row.OpenWorldHint = null;
        row.SeenFingerprint = McpClientToolFingerprint.Of(new Tool { Name = name });
        row.LastSeenUtc = now;
        row.GoneUtc = null;
        row.UnusableReason = McpClientToolUnusableReason.SchemaInvalid;
    }

    private static string? Clean(string? text, int maxLength, bool allowLineBreaks) =>
        text is null ? null : TextSanitizer.Clean(TextSanitizer.RemoveFormatCharacters(text), maxLength, allowLineBreaks);

    private static string? Clip(string? text, int maxLength) => text is null ? null : TextSanitizer.CleanName(text, maxLength);

    private McpClientCall Audit(McpClientAuditKind kind, McpClientConnection connection, McpClientConnectionStatus status, int durationMs) =>
        new() { OwnerId = connection.OwnerId, OccurredUtc = Now(), Kind = kind, ConnectionId = connection.Id, ConnectionName = connection.Name, Outcome = (short)status, DurationMs = durationMs };

    private DateTime Now() => time.GetUtcNow().UtcDateTime;

    [GeneratedRegex(@"^[a-zA-Z0-9_-]{1,64}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ToolKeyPattern();
}
