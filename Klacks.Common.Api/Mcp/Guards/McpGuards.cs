// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Common.Api.Mcp.Auth;
using Klacks.Common.Api.Mcp.Tools;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;

namespace Klacks.Common.Api.Mcp.Guards;

/// <summary>
/// Checks an app runs in its own tests against its built (or started) host, with any test framework: each returns the violations as
/// readable lines, empty when all is well. <see cref="EndpointViolations"/>: the MCP route is mapped and requires the MCP policy; no other
/// endpoint names the MCP policy or the MCP scheme; every owner route of the area (<c>api/mcp/…</c>) is pinned to the owner scheme alone.
/// <see cref="ToolViolations"/>: every app tool meets <see cref="McpToolRules"/> (scope rules included) and every tool registered with the
/// SDK itself states its read-only and destructive hints; when the app declares scopes there is no such SDK tool at all. <see cref="LogFilterViolations"/>: the token handler logs nothing below Warning and the SDK's category
/// nothing at all (an app's own logging configuration can override the library's filters).
/// </summary>
public static class McpGuards
{
    private const string OwnerRoutePrefix = "api/mcp/";
    private const string NoMcpRoute = "No endpoint carries the MCP route metadata: MapKlacksCommonMcp is not called.";
    private const string McpRouteWithoutPolicy = "The MCP route does not require the MCP token policy: ";
    private const string ForeignMcpAuth = "An endpoint outside the MCP route accepts the MCP policy or scheme: ";
    private const string OwnerRouteNotPinned = "An owner route of the MCP area is not pinned to the owner scheme alone: ";
    private const string InvalidTool = "An MCP tool breaks the tool rules: ";
    private const string SdkToolWithoutHints = "An MCP tool registered with the SDK states no read-only or destructive hint: ";
    private const string InvalidToolScopes = "An MCP tool breaks the scope rules (AllowedScopes against the declared Scopes): ";
    private const string SdkToolWithScopes = "An MCP tool is registered with the SDK while the app declares scopes: ";
    private const string HandlerLogsTooMuch = "The MCP token handler logs below Warning: ";
    private const string SdkLogs = "The MCP SDK logs: ";

    /// <param name="services">The app's built services</param>
    /// <param name="ownerScheme">The app's owner scheme</param>
    public static IReadOnlyList<string> EndpointViolations(IServiceProvider services, string ownerScheme)
    {
        var endpoints = services.GetRequiredService<EndpointDataSource>().Endpoints;
        var violations = new List<string>();
        var mcpRoutes = endpoints.Where(endpoint => endpoint.Metadata.GetMetadata<McpEndpointMetadata>() is not null).ToList();
        if (mcpRoutes.Count == 0)
        {
            violations.Add(NoMcpRoute);
        }

        violations.AddRange(mcpRoutes.Where(endpoint => !NamesMcp(endpoint)).Select(endpoint => McpRouteWithoutPolicy + Name(endpoint)));
        foreach (var endpoint in endpoints.Where(endpoint => endpoint.Metadata.GetMetadata<McpEndpointMetadata>() is null))
        {
            if (NamesMcp(endpoint))
            {
                violations.Add(ForeignMcpAuth + Name(endpoint));
            }

            if (Pattern(endpoint)?.StartsWith(OwnerRoutePrefix, StringComparison.Ordinal) == true && !IsPinnedTo(endpoint, ownerScheme))
            {
                violations.Add(OwnerRouteNotPinned + Name(endpoint));
            }
        }

        return violations;
    }

    /// <param name="services">The app's built services</param>
    public static IReadOnlyList<string> ToolViolations(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var violations = scope.ServiceProvider.GetServices<IKcMcpTool>()
            .Where(tool => !McpToolRules.AreValid([tool.Descriptor]))
            .Select(tool => InvalidTool + (tool.Descriptor?.Name ?? tool.GetType().Name))
            .ToList();
        var descriptors = scope.ServiceProvider.GetServices<IKcMcpTool>().Select(tool => tool.Descriptor).ToList();
        if (violations.Count == 0 && !McpToolRules.AreValid(descriptors))
        {
            violations.Add(InvalidTool + string.Join(", ", descriptors.Select(descriptor => descriptor.Name)));
        }

        var declared = services.GetRequiredService<IOptions<KlacksCommonOptions>>().Value.Mcp.Scopes;
        violations.AddRange(descriptors.Where(descriptor => !McpToolRules.HaveValidScopes([descriptor], declared))
            .Select(descriptor => InvalidToolScopes + descriptor?.Name));
        var sdkTools = services.GetRequiredService<IOptions<McpServerOptions>>().Value.ToolCollection ?? [];
        violations.AddRange(sdkTools.Where(tool => !McpToolRules.HaveHints([tool])).Select(tool => SdkToolWithoutHints + tool.ProtocolTool.Name));
        violations.AddRange(sdkTools.Where(tool => !McpToolRules.SdkToolsFitScopes([tool], declared)).Select(tool => SdkToolWithScopes + tool.ProtocolTool.Name));
        return violations;
    }

    /// <param name="services">The app's built services</param>
    public static IReadOnlyList<string> LogFilterViolations(IServiceProvider services)
    {
        var factory = services.GetRequiredService<ILoggerFactory>();
        var handlerCategory = typeof(McpTokenAuthenticationHandler).FullName!;
        var violations = new List<string>();
        if (factory.CreateLogger(handlerCategory).IsEnabled(LogLevel.Information))
        {
            violations.Add(HandlerLogsTooMuch + handlerCategory);
        }

        if (factory.CreateLogger(McpServiceCollectionExtensions.SdkLogCategory).IsEnabled(LogLevel.Critical))
        {
            violations.Add(SdkLogs + McpServiceCollectionExtensions.SdkLogCategory);
        }

        return violations;
    }

    private static bool NamesMcp(Endpoint endpoint) =>
        endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(data =>
            data.Policy == KcMcpAuthentication.PolicyName || SchemesOf(data.AuthenticationSchemes).Contains(KcMcpAuthentication.SchemeName))
        || endpoint.Metadata.GetOrderedMetadata<AuthorizationPolicy>().Any(policy => policy.AuthenticationSchemes.Contains(KcMcpAuthentication.SchemeName));

    private static bool IsPinnedTo(Endpoint endpoint, string ownerScheme) =>
        endpoint.Metadata.GetOrderedMetadata<AuthorizationPolicy>().Any(policy =>
            policy.AuthenticationSchemes.Count == 1 && policy.AuthenticationSchemes[0] == ownerScheme);

    private static IEnumerable<string> SchemesOf(string? schemes) =>
        (schemes ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string? Pattern(Endpoint endpoint) => (endpoint as RouteEndpoint)?.RoutePattern.RawText?.TrimStart('/');

    private static string Name(Endpoint endpoint) => endpoint.DisplayName ?? Pattern(endpoint) ?? nameof(Endpoint);
}
