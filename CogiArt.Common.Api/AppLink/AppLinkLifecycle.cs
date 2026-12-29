// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Llm.Settings;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// The owner reset of the AppLink area. A linked app loses its link and every provider it inherited, with the copied key and (by
/// cascade) the models and their task choices; what the owner entered stays, and so does the kept conversation retention, which
/// decides what is deleted. A source app deletes the waiting codes and revokes every connected app; a revoked row stays, so the app
/// is told and drops its copy. The open emergency links and their session end; the owner's notice of a used one stays. Each part does
/// nothing when the app's model has no table for it.
/// </summary>
public static class AppLinkLifecycle
{
    /// <summary>The owner signed in normally: the open emergency links and the session of a used one end.</summary>
    /// <param name="context">The app's database context, inside the sign-in's transaction, which holds the lock of the owner row</param>
    /// <param name="nowUtc">The time of the sign-in</param>
    internal static Task OwnerSignedInAsync(DbContext context, DateTime nowUtc) => EmergencyLinkLifecycle.EndAllAsync(context, nowUtc);

    /// <summary>Whether the app's model has the table of the connected apps; without it no code can wait.</summary>
    internal static bool IsSource(DbContext context) => context.Model.FindEntityType(typeof(AppLinkClient)) is not null;

    /// <summary>
    /// Deletes every waiting link code, also one offered by root; connected apps stay. Does nothing in an app that is no source.
    /// </summary>
    /// <param name="context">The app's database context, inside a transaction that holds the lock of the owner row</param>
    internal static async Task EndWaitingCodesAsync(DbContext context)
    {
        if (IsSource(context))
        {
            await context.Set<AppLinkClient>().Where(client => client.State == AppLinkClientState.Waiting)
                .ExecuteDeleteAsync(CancellationToken.None);
        }
    }

    /// <summary>
    /// The way back from the house: the link and the shared sections go, only the kept conversation retention stays; the inherited
    /// providers stay with their keys and are this app's own from now on, as after a disconnect. Open emergency links and their session end, and the waiting connection codes go.
    /// Apps already connected to this one stay.
    /// </summary>
    /// <param name="context">The app's database context, inside the step's transaction, which holds the lock of the owner row</param>
    /// <param name="occurredUtc">The time of the step</param>
    public static async Task LeaveHouseAsync(DbContext context, DateTime occurredUtc)
    {
        var none = CancellationToken.None;
        await EmergencyLinkLifecycle.EndAllAsync(context, occurredUtc);
        if (context.Model.FindEntityType(typeof(AppLinkSource)) is not null)
        {
            await context.Set<AppLinkSource>().ExecuteDeleteAsync(none);
        }

        if (context.Model.FindEntityType(typeof(AppLinkSharedSection)) is not null)
        {
            await context.Set<AppLinkSharedSection>()
                .Where(row => row.Section != AppLinkLocalSections.ConversationRetention).ExecuteDeleteAsync(none);
        }

        if (context.Model.FindEntityType(typeof(LlmProviderSetting)) is not null)
        {
            await context.Set<LlmProviderSetting>().Where(provider => provider.IsShared)
                .ExecuteUpdateAsync(setters => setters.SetProperty(provider => provider.IsShared, false), none);
        }

        await EndWaitingCodesAsync(context);
    }

    /// <param name="context">The app's database context, inside the reset's transaction, which holds the lock of the owner row</param>
    /// <param name="occurredUtc">The time of the reset</param>
    public static async Task ResetAsync(DbContext context, DateTime occurredUtc)
    {
        var none = CancellationToken.None;
        await EmergencyLinkLifecycle.EndAllAsync(context, occurredUtc);
        if (context.Model.FindEntityType(typeof(AppLinkSource)) is not null)
        {
            await context.Set<AppLinkSource>().ExecuteDeleteAsync(none);
        }

        if (context.Model.FindEntityType(typeof(AppLinkSharedSection)) is not null)
        {
            await context.Set<AppLinkSharedSection>()
                .Where(row => row.Section != AppLinkLocalSections.ConversationRetention).ExecuteDeleteAsync(none);
        }

        if (context.Model.FindEntityType(typeof(LlmProviderSetting)) is not null)
        {
            await context.Set<LlmProviderSetting>().Where(provider => provider.IsShared).ExecuteDeleteAsync(none);
        }

        await EndWaitingCodesAsync(context);
        if (IsSource(context))
        {
            await context.Set<AppLinkClient>()
                .Where(client => client.State == AppLinkClientState.Active)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(client => client.State, AppLinkClientState.Revoked)
                        .SetProperty(client => client.RevokedUtc, occurredUtc),
                    none);
        }
    }
}
