// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.McpClient.Address;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using SdkClient = ModelContextProtocol.Client.McpClient;

namespace CogiArt.Common.Api.McpClient.Remote;

/// <summary>
/// The one place the McpClient area talks to another app's MCP server. Each operation takes a slot of
/// <see cref="McpClientConcurrencyGate"/>, opens its own Streamable HTTP transport over the area's named client (no standalone GET stream,
/// the connection's token in that transport's headers only, the client not owned, no logger, no OAuth, no sampling, elicitation or roots
/// handler), runs under a linked token cancelled after its deadline (the body included, because the SDK reads with
/// <c>ResponseHeadersRead</c>), and disposes the SDK client afterwards (its session-ending DELETE is bounded by
/// <see cref="McpClientSessionEndHandler"/>). For a tool call the operation carries a <see cref="McpClientCallSendState"/> (through
/// <see cref="McpClientCallSendHandler.Current"/>), armed right before tools/call, so a failure tells whether the call may have run (a
/// JSON-RPC refusal code of <see cref="McpClientRefusalCodes"/> says it did not); a cancellation by the caller after such a send is thrown
/// as <see cref="McpClientCallAbortedAfterSendException"/>. A failure is classified by status code and exception type only
/// (<see cref="McpClientRemoteFailure"/>), any exception the SDK throws included (an unknown one is a ProtocolError); only a cancellation
/// by the caller is passed on. One operation per address runs at a time (<see cref="McpClientConcurrencyGate"/>).
/// </summary>
/// <param name="clients">The app's HTTP client factory</param>
/// <param name="gate">The process-wide slots</param>
/// <param name="time">The clock of the durations</param>
public sealed class RemoteMcpServerClient(IHttpClientFactory clients, McpClientConcurrencyGate gate, TimeProvider time)
{
    private const string BearerScheme = "Bearer";
    private const int UnauthorizedStatus = (int)HttpStatusCode.Unauthorized;
    private const int ForbiddenStatus = (int)HttpStatusCode.Forbidden;
    private const int FirstRedirectStatus = 300;
    private const int FirstClientErrorStatus = 400;
    private const int FirstServerErrorStatus = 500;

    /// <summary>Opens the connection and reports what the server said about itself.</summary>
    public Task<McpClientRemoteResult<McpClientServerInfo>> TestAsync(string url, string token, int deadlineSeconds, CancellationToken cancellationToken) =>
        RunAsync(url, token, deadlineSeconds, (client, _) => Task.FromResult(Info(client)), cancellationToken);

    /// <summary>Lists the tools, every page, but at most <paramref name="maxTools"/> + 1.</summary>
    public Task<McpClientRemoteResult<McpClientListing>> ListAsync(
        string url, string token, int maxTools, int deadlineSeconds, CancellationToken cancellationToken) =>
        RunAsync(url, token, deadlineSeconds, async (client, token) =>
        {
            var tools = new List<Tool>();
            string? cursor = null;
            do
            {
                var page = await client.ListToolsAsync(new ListToolsRequestParams { Cursor = cursor }, token);
                tools.AddRange(page.Tools);
                cursor = page.NextCursor;
            }
            while (cursor is not null && tools.Count <= maxTools);

            return new McpClientListing(Info(client), tools.Take(maxTools + 1).ToList());
        }, cancellationToken);

    /// <summary>
    /// Calls one tool with the given arguments, but only after initialize said the server is the accepted one: no or another name ends in
    /// ServerChanged, another version than <paramref name="expectedVersion"/> (when given) in VersionChanged, both before tools/call.
    /// </summary>
    /// <param name="url">The connection's address</param>
    /// <param name="token">The connection's token</param>
    /// <param name="toolName">The tool</param>
    /// <param name="arguments">The arguments, or null</param>
    /// <param name="expectedName">The accepted server name (as stored)</param>
    /// <param name="expectedVersion">The server version seen last (as stored), or null to accept any</param>
    /// <param name="deadlineSeconds">The deadline of the whole call</param>
    /// <param name="cancellationToken">Ends the call early</param>
    public Task<McpClientRemoteResult<CallToolResult>> CallAsync(
        string url, string token, string toolName, JsonObject? arguments, string? expectedName, string? expectedVersion, int deadlineSeconds,
        CancellationToken cancellationToken) =>
        CallAsync(url, token, toolName, arguments, expectedName, expectedVersion, deadlineSeconds, null, cancellationToken);

    /// <summary>
    /// The same call with a last question right before tools/call, after the slot and initialize: a no ends it in Withheld, nothing sent.
    /// </summary>
    internal Task<McpClientRemoteResult<CallToolResult>> CallAsync(
        string url, string token, string toolName, JsonObject? arguments, string? expectedName, string? expectedVersion, int deadlineSeconds,
        Func<CancellationToken, Task<bool>>? maySend, CancellationToken cancellationToken)
    {
        var send = new McpClientCallSendState();
        return RunAsync(url, token, deadlineSeconds, async (client, token) =>
        {
            var name = McpClientServerIdentity.Name(client.ServerInfo?.Name);
            if (name is null || !string.Equals(name, expectedName, StringComparison.Ordinal))
            {
                throw new McpClientServerIdentityException(McpClientRemoteFailure.ServerChanged);
            }

            if (expectedVersion is not null && !string.Equals(McpClientServerIdentity.Version(client.ServerInfo?.Version), expectedVersion, StringComparison.Ordinal))
            {
                throw new McpClientServerIdentityException(McpClientRemoteFailure.VersionChanged);
            }

            if (maySend is not null && !await maySend(token))
            {
                throw new McpClientServerIdentityException(McpClientRemoteFailure.Withheld);
            }

            send.Arm();
            return await client.CallToolAsync(new CallToolRequestParams { Name = toolName, Arguments = Arguments(arguments) }, token);
        }, cancellationToken, send);
    }

    public override string ToString() => nameof(RemoteMcpServerClient);

    internal static McpClientRemoteFailure Classify(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            switch (current)
            {
                case LlmResponseTooLargeException:
                    return McpClientRemoteFailure.TooLarge;
                case McpClientAddressRefusedException:
                    return McpClientRemoteFailure.AddressRefused;
                case HttpRequestException { StatusCode: { } status }:
                    return Status((int)status);
            }
        }

        return exception is HttpRequestException ? McpClientRemoteFailure.Unreachable : McpClientRemoteFailure.ProtocolError;
    }

    private static McpClientRemoteFailure Status(int status) => status switch
    {
        UnauthorizedStatus or ForbiddenStatus => McpClientRemoteFailure.Unauthorized,
        >= FirstRedirectStatus and < FirstClientErrorStatus => McpClientRemoteFailure.Redirected,
        >= FirstServerErrorStatus => McpClientRemoteFailure.ServerError,
        _ => McpClientRemoteFailure.ProtocolError,
    };

    private static McpClientServerInfo Info(SdkClient client) =>
        new(client.ServerInfo?.Name, client.ServerInfo?.Version, client.NegotiatedProtocolVersion, McpClientTokenScopes.Read(client.ServerCapabilities));

    private static Dictionary<string, JsonElement>? Arguments(JsonObject? arguments) =>
        arguments?.ToDictionary(pair => pair.Key, pair => JsonSerializer.SerializeToElement(pair.Value));

    private async Task<McpClientRemoteResult<T>> RunAsync<T>(
        string url, string token, int deadlineSeconds, Func<SdkClient, CancellationToken, Task<T>> operation, CancellationToken cancellationToken,
        McpClientCallSendState? send = null)
        where T : class
    {
        var started = time.GetTimestamp();
        using var deadline = McpClientCallDeadline.Start(deadlineSeconds, cancellationToken);
        if (!await gate.EnterAsync(url, deadline.Token))
        {
            cancellationToken.ThrowIfCancellationRequested();
            return new(null, McpClientRemoteFailure.Busy, Elapsed(started));
        }

        try
        {
            McpClientCallSendHandler.Current.Value = send;
            var http = clients.CreateClient(McpClientHttpClientNames.Remote);
            var transport = new HttpClientTransport(
                new HttpClientTransportOptions
                {
                    Endpoint = new Uri(url),
                    TransportMode = HttpTransportMode.StreamableHttp,
                    EnableStandaloneGetStream = false,
                    AdditionalHeaders = new Dictionary<string, string> { [nameof(HttpRequestHeaders.Authorization)] = BearerScheme + " " + token },
                },
                http,
                loggerFactory: null,
                ownsHttpClient: false);
            var options = new McpClientOptions { InitializationTimeout = TimeSpan.FromSeconds(deadlineSeconds) };
            await using var client = await SdkClient.CreateAsync(transport, options, null, deadline.Token);
            var value = await operation(client, deadline.Token);
            return new(value, null, Elapsed(started));
        }
        catch (McpClientServerIdentityException identity)
        {
            return new(null, identity.Failure, Elapsed(started));
        }
        catch (Exception exception) when (cancellationToken.IsCancellationRequested && MayHaveRun(send, exception))
        {
            throw new McpClientCallAbortedAfterSendException(Elapsed(started), exception, cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(null, McpClientRemoteFailure.Timeout, Elapsed(started), MayHaveRun(send, null));
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new(null, deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested
                ? McpClientRemoteFailure.Timeout
                : Classify(exception), Elapsed(started), MayHaveRun(send, exception), RefusedAtSignIn(send, exception));
        }
        finally
        {
            gate.Release(url);
        }
    }

    private static bool RefusedAtSignIn(McpClientCallSendState? send, Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is HttpRequestException { StatusCode: { } status })
            {
                return send is { WasSent: false } && status == HttpStatusCode.Unauthorized;
            }
        }

        return false;
    }

    private static bool MayHaveRun(McpClientCallSendState? send, Exception? exception) =>
        send?.MayHaveRun == true && (exception is null || !McpClientRefusalCodes.Refused(exception));

    private int Elapsed(long started) => (int)time.GetElapsedTime(started).TotalMilliseconds;
}
