// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Confirm;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using CogiArt.Common.Api.Mcp;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Puts the hosting steps in front of the app's own pipeline, so the app's order can neither skip nor invert them. Local mode: the
/// <c>Permissions-Policy</c> header (<see cref="KcHostingOptions.EffectivePermissionsPolicy"/>: automatic by the speech area, blank sends
/// none, an app's own header wins, decided when the answer starts), the host
/// filter (this computer's names) and the Origin rule, each unless opted out. Server mode: the host filter (also for hosts built without the default one), 503 until the start check has verified the sockets (<see cref="KcUnixSocketGate"/>), forwarded headers (<c>X-Forwarded-For</c>, <c>X-Forwarded-Proto</c>, one hop) from the trusted proxy only (behind
/// the Unix socket only for a connection without an IP address, which is the socket; otherwise only from an address in
/// <c>TrustedProxyNetwork</c>, never from a connection without one;
/// loopback never), the leftover check (<see cref="KcForwardedHeadersState"/>), HSTS on https answers, the security headers
/// (<see cref="KcSecurityHeadersMiddleware"/>) and the Origin rule (<see cref="KcOriginRuleMiddleware"/>). The library uses its own
/// forwarded-headers options and leaves the app's <c>ForwardedHeadersOptions</c> alone; the app must not call <c>UseForwardedHeaders</c>
/// itself in the server mode. <b>Assumption</b> of the socket trust: a connection without <c>RemoteIpAddress</c> is the proxy's socket;
/// it holds because the start check allows no other listener next to the sockets (named pipes refused, bound addresses compared after the
/// start) and Kestrel gives every TCP connection an address.
/// </summary>
/// <param name="options">The hosting options</param>
/// <param name="listeners">Where the API listens, read once at the start</param>
public sealed class KcHostingStartupFilter(IOptions<CogiArtCommonOptions> options, KcListeners listeners) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        var hosting = options.Value.Hosting;
        var confirms = KcConfirmEndpoints.IsUsed(app.ApplicationServices);
        if (confirms)
        {
            KcConfirmPage.KeepToItself(app);
        }

        if (hosting.IsServer)
        {
            var gate = app.ApplicationServices.GetRequiredService<KcUnixSocketGate>();
            app.Use((context, following) =>
            {
                if (gate.IsOpen)
                {
                    return following(context);
                }

                context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                return Task.CompletedTask;
            });
            app.UseHostFiltering();
            if (KcHostingConfigurationCheck.TrustsUnixSocketProxy(hosting.TrustedProxyNetwork, listeners))
            {
                app.Use((context, following) =>
                {
                    if (context.Connection.RemoteIpAddress is null)
                    {
                        context.Features.Set(KcProxySocketConnection.Instance);
                    }

                    return following(context);
                });
            }

            UseForwardedHeaders(app, hosting);
            var mcp = options.Value.Mcp;
            if (mcp.Enabled && mcp.ServerAccess != McpServerAccess.AsRouted)
            {
                app.UseMiddleware<KcMcpServerAccessMiddleware>(mcp.ServerAccess, mcp.Route);
            }
            app.Use((context, following) =>
            {
                if (context.Request.Headers.ContainsKey(ForwardedHeadersDefaults.XForwardedForHeaderName)
                    || context.Request.Headers.ContainsKey(ForwardedHeadersDefaults.XForwardedProtoHeaderName))
                {
                    context.RequestServices.GetRequiredService<KcForwardedHeadersState>().Report();
                }

                return following(context);
            });
            app.UseMiddleware<HstsMiddleware>(Options.Create(new HstsOptions
            {
                MaxAge = TimeSpan.FromDays(hosting.HstsMaxAgeDays),
                IncludeSubDomains = hosting.HstsIncludeSubDomains,
                Preload = hosting.HstsPreload,
            }));
            app.UseMiddleware<KcSecurityHeadersMiddleware>();
            app.UseMiddleware<KcOriginRuleMiddleware>();
        }
        else
        {
            var permissionsPolicy = hosting.EffectivePermissionsPolicy(options.Value.Speech.Enabled);
            if (permissionsPolicy is not null)
            {
                app.Use((context, following) =>
                {
                    context.Response.OnStarting(() =>
                    {
                        KcSecurityHeadersMiddleware.SetUnlessPresent(
                            context.Response.Headers, KcSecurityHeadersMiddleware.PermissionsPolicyHeaderName, permissionsPolicy);
                        return Task.CompletedTask;
                    });
                    return following(context);
                });
            }

            if (hosting.LocalHostFilteringEnabled)
            {
                app.UseHostFiltering();
            }

            if (hosting.LocalOriginRuleEnabled)
            {
                app.UseMiddleware<KcOriginRuleMiddleware>();
            }
        }

        if (hosting.FrameOrigins is { Count: > 0 })
        {
            KcFrameSignal.Use(app);
        }

        if (confirms)
        {
            KcConfirmPage.RefuseOtherKinds(app);
        }

        next(app);
    };

    private void UseForwardedHeaders(IApplicationBuilder app, KcHostingOptions hosting)
    {
        var forwarded = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            ForwardLimit = KcHostingDefaults.ForwardLimit,
        };
        forwarded.KnownProxies.Clear();
        forwarded.KnownIPNetworks.Clear();
        if (KcHostingConfigurationCheck.TrustsUnixSocketProxy(hosting.TrustedProxyNetwork, listeners))
        {
            app.UseWhen(context => context.Connection.RemoteIpAddress is null, socket => socket.UseForwardedHeaders(forwarded));
            return;
        }

        if (KcHostingConfigurationCheck.TryParseNetwork(hosting.TrustedProxyNetwork, out var network))
        {
            forwarded.KnownIPNetworks.Add(network);
            app.UseWhen(context => context.Connection.RemoteIpAddress is not null, tcp => tcp.UseForwardedHeaders(forwarded));
        }
    }
}
