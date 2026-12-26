// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.Devices.Pairing;
using CogiArt.Common.Api.Devices.Store;
using CogiArt.Common.Api.McpClient.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Auth.Maintenance;

/// <summary>
/// The reset of every way in (ported from the reference app), in one transaction: the owner row goes (with it the password hash and the
/// authenticator, and by cascading foreign keys the recovery codes and the sessions), every MCP token goes when the app's model has the
/// MCP table (one issued for another app stays as a revoked row, so nothing issues it again without a new yes), every paired device when it has the Devices tables (their audit stays), every McpClient connection (stored tokens of
/// other apps, with their tools) when it has the McpClient tables (the audit stays), every link to another CogiArt app when it has the
/// AppLink tables (<see cref="AppLinkLifecycle"/>), every passkey when it has their table (one row in the sign-in log), every row of the brake goes (all locks lifted),
/// and one <see cref="SignInEventKind.SignInReset"/> row is written; the rest of
/// the sign-in log and every other table of the app stay. The next start asks for the setup again (with a new setup code where one is
/// required). An owner who signs in at the house (marked row or <c>Auth.SignInAtHouse</c>) stays one: an empty marked row takes the
/// place of the old one in the same transaction, so the reset opens no setup.
/// </summary>
/// <param name="context">The app's database context</param>
/// <param name="pairingCodes">Forgets open pairing codes of devices</param>
/// <param name="options">The Auth settings</param>
/// <param name="notifier">Tells the owner, after the commit, which passkeys were removed</param>
public sealed class OwnerReset<TContext>(
    TContext context, IPairingCodeRevoker? pairingCodes = null, IOptions<CogiArtCommonOptions>? options = null,
    OwnerSecurityNotifier? notifier = null) : IOwnerReset
    where TContext : DbContext
{
    private const string DatabaseNameFormat = "{0} on {1}";

    public string DatabaseName
    {
        get
        {
            var connection = context.Database.GetDbConnection();
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, DatabaseNameFormat, connection.Database, connection.DataSource);
        }
    }

    public Task<bool> OwnerExistsAsync(CancellationToken cancellationToken) => context.Set<OwnerAccount>().AnyAsync(cancellationToken);

    public async Task<OwnerOrigin> OwnerOriginAsync(CancellationToken cancellationToken) =>
        await context.Set<OwnerAccount>().Where(owner => owner.Id == SingleOwnerId.OwnerId)
            .Select(owner => (bool?)owner.SignInAtHouse).SingleOrDefaultAsync(cancellationToken) switch
        {
            null => OwnerOrigin.None,
            true => OwnerOrigin.House,
            false => OwnerOrigin.Own,
        };

    public bool CanSignInAtHouse => context.Model.FindEntityType(typeof(AppLinkSource)) is not null;

    public async Task<bool> HasHouseTraceAsync(CancellationToken cancellationToken) =>
        await context.Set<OwnerAccount>().AnyAsync(owner => owner.SignInAtHouse, cancellationToken)
        || (CanSignInAtHouse && await context.Set<AppLinkSource>().AnyAsync(cancellationToken));

    public async Task<bool> HasPendingMigrationsAsync(CancellationToken cancellationToken) =>
        (await context.Database.GetPendingMigrationsAsync(cancellationToken)).Any();

    public Task<bool> ResetAsync(DateTime occurredUtc) => RemoveAsync(occurredUtc, fromHouse: false);

    public Task ReturnFromHouseAsync(DateTime occurredUtc) => RemoveAsync(occurredUtc, fromHouse: true);

    private async Task<bool> RemoveAsync(DateTime occurredUtc, bool fromHouse)
    {
        var none = CancellationToken.None;
        await using var transaction = await context.Database.BeginTransactionAsync(none);
        await context.Database.SqlQueryRaw<string>(AuthTables.OwnerRowLockSql, SingleOwnerId.OwnerId).ToListAsync(none);
        var existed = await OwnerExistsAsync(none);
        var atHouse = !fromHouse && (options?.Value.Auth.SignInAtHouse == true
            || await context.Set<OwnerAccount>().AnyAsync(owner => owner.SignInAtHouse, none));
        if (context.Model.FindEntityType(typeof(McpAccessToken)) is not null)
        {
            await context.Set<McpAccessToken>().Where(token => token.IssuedFor == null).ExecuteDeleteAsync(none);
            await McpTokenRepository<TContext>.RevokeAsync(context.Set<McpAccessToken>(), occurredUtc, none);
        }

        await PairedDeviceLifecycle.DeleteAllAsync(context, pairingCodes);
        if (fromHouse)
        {
            await AppLinkLifecycle.LeaveHouseAsync(context, occurredUtc);
        }
        else
        {
            await McpClientLifecycle.DeleteAllAsync(context, occurredUtc);
            await AppLinkLifecycle.ResetAsync(context, occurredUtc);
        }

        var removedPasskeys = await PasskeyRemoval.RemoveAllAsync(context, occurredUtc, method: null, device: null);
        await context.Set<OwnerSession>().ExecuteDeleteAsync(none);
        await context.Set<OwnerRecoveryCode>().ExecuteDeleteAsync(none);
        await context.Set<OwnerAccount>().ExecuteDeleteAsync(none);
        await context.Set<AuthThrottleEntry>().ExecuteDeleteAsync(none);
        var entry = new SignInEvent
        {
            Id = Guid.NewGuid(),
            OccurredUtc = occurredUtc,
            Kind = SignInEventKind.SignInReset,
            Outcome = SignInEventOutcome.Succeeded,
            DevicePlatform = DevicePlatform.Unknown,
            DeviceBrowser = DeviceBrowser.Other,
        };
        context.Set<SignInEvent>().Add(entry);
        var marked = atHouse
            ? new OwnerAccount
            {
                Id = SingleOwnerId.OwnerId, SignInAtHouse = true, CreatedUtc = occurredUtc, PasswordChangedUtc = occurredUtc,
            }
            : null;
        if (marked is not null)
        {
            context.Set<OwnerAccount>().Add(marked);
        }

        try
        {
            await context.SaveChangesAsync(none);
            await transaction.CommitAsync(none);
        }
        finally
        {
            context.Entry(entry).State = EntityState.Detached;
            if (marked is not null)
            {
                context.Entry(marked).State = EntityState.Detached;
            }
        }

        if (notifier is not null)
        {
            await notifier.TellEachAsync(OwnerSecurityNoticeKind.PasskeyRemoved, removedPasskeys);
        }

        return existed;
    }
}