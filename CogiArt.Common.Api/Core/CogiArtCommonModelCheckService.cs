// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Core;

/// <summary>
/// Stops the host start when the app's EF model and the area switches disagree (<see cref="CogiArtCommonModelCheck"/>). It resolves the
/// app's context in its own scope and reads only its model; no database is asked. A hosted service, so a headless host without a
/// request pipeline is checked too.
/// </summary>
/// <param name="scopes">Creates the scope the app's context is resolved in</param>
/// <param name="options">The area switches</param>
public sealed class CogiArtCommonModelCheckService<TContext>(IServiceScopeFactory scopes, IOptions<CogiArtCommonOptions> options) : IHostedService
    where TContext : DbContext
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var model = scope.ServiceProvider.GetRequiredService<TContext>().Model;
        var mismatches = CogiArtCommonModelCheck.Mismatches(model, options.Value.Speech.Enabled, options.Value.Llm.Enabled, options.Value.Mcp.Enabled, options.Value.Auth.Enabled,
            options.Value.Devices.Enabled, options.Value.McpClient.Enabled, options.Value.AppLink.SourceEnabled, options.Value.AppLink.LinkedEnabled,
            options.Value.Profile.Enabled, options.Value.AppLink.SignInOnlyEnabled, options.Value.OwnerNotices.Enabled,
            options.Value.Auth.PasskeyOrigin is not null, options.Value.AboutMe.Enabled,
            options.Value.ConversationRetention.Enabled, options.Value.Llm.Enabled && options.Value.Llm.CountDailyUsage);
        if (mismatches.Count > 0)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, mismatches));
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
