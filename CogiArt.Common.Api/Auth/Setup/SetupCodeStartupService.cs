// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Auth.Setup;

/// <summary>
/// At host start, when a setup code is required: issues (or keeps) the code while no owner exists, otherwise deletes a leftover code
/// file. A database that cannot be read is logged by its exception type and does not stop the start in the local mode (the setup routes
/// then refuse); in the server mode it stops the start, so the authenticator rule below is never skipped. In the
/// server mode (unless <c>Auth.AllowPasswordOnlyInServerMode</c>) an owner without an authenticator stops the start with
/// <see cref="KcAuthOptions.ServerOwnerWithoutAuthenticatorMessage"/>: the server mode never signs in on the password alone.
/// </summary>
/// <param name="scopes">Opens a scope for the owner lookup</param>
/// <param name="gate">The setup code gate</param>
/// <param name="options">The hosting mode and the Auth options</param>
/// <param name="logger">Receives a failed lookup</param>
/// <param name="page">A page left by the last run goes</param>
public sealed class SetupCodeStartupService(
    IServiceScopeFactory scopes, ISetupCodeGate gate, IOptions<CogiArtCommonOptions> options, ILogger<SetupCodeStartupService> logger,
    SetupLinkFile? page = null) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        page?.Remove();
        var common = options.Value;
        if (common.Auth.SignInAtHouse)
        {
            // Never a setup code and no authenticator of its own: whatever the database holds, the door stays closed.
            gate.Retire();
            logger.LogInformation("The owner signs in at the house; this app takes no password of its own and asks for no setup");
            return;
        }

        OwnerAccount? owner;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            owner = await scope.ServiceProvider.GetRequiredService<IOwnerAccountRepository>().FindAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            if (common.Auth.NeedsAuthenticatorAtSetup(common.Hosting))
            {
                throw new InvalidOperationException(KcAuthOptions.OwnerStateUnreadableMessage, exception);
            }

            logger.LogWarning("The owner setup state could not be read at start ({ExceptionType}); no setup code was issued", exception.GetType().Name);

            return;
        }

        if (owner?.SignInAtHouse == true)
        {
            gate.Retire();
            logger.LogError(
                "The owner is marked as signing in at the house, but Auth.SignInAtHouse is not set: the door stays closed. Set it in the environment or the installation settings of this app");
            return;
        }

        if (!gate.IsRequired)
        {
            return;
        }

        if (owner is null)
        {
            gate.Issue();
            return;
        }

        gate.Retire();
        if (common.Auth.NeedsAuthenticatorAtSetup(common.Hosting) && !owner.HasTotp)
        {
            throw new InvalidOperationException(KcAuthOptions.ServerOwnerWithoutAuthenticatorMessage);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}