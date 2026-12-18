// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Auth.Accounts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Klacks.Common.Api.Auth.Setup;

/// <summary>
/// At host start, when a setup code is required: issues (or keeps) the code while no owner exists, otherwise deletes a leftover code
/// file. A database that cannot be read is logged by its exception type and never stops the start (the setup routes then refuse).
/// </summary>
/// <param name="scopes">Opens a scope for the owner lookup</param>
/// <param name="gate">The setup code gate</param>
/// <param name="logger">Receives a failed lookup</param>
public sealed class SetupCodeStartupService(IServiceScopeFactory scopes, ISetupCodeGate gate, ILogger<SetupCodeStartupService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!gate.IsRequired)
        {
            return;
        }

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var owner = await scope.ServiceProvider.GetRequiredService<IOwnerAccountRepository>().FindAsync(cancellationToken);
            if (owner is null)
            {
                gate.Issue();
            }
            else
            {
                gate.Retire();
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("The owner setup state could not be read at start ({ExceptionType}); no setup code was issued", exception.GetType().Name);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}