// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Llm.Settings;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// The owner reset of the AppLink area. A linked app loses its link and every provider it inherited, with the copied key and (by
/// cascade) the models and their task choices; what the owner entered stays. A source app deletes the waiting codes and revokes every
/// connected app; a revoked row stays, so the app is told and drops its copy. Each part does nothing when the app's model has no table
/// for it.
/// </summary>
public static class AppLinkLifecycle
{
    /// <param name="context">The app's database context, inside the reset's transaction</param>
    /// <param name="occurredUtc">The time of the reset</param>
    /// <summary>
    /// After data was restored from a backup, before the app starts: what root attested about the link no longer holds, the app is
    /// paired again.
    /// </summary>
    public static async Task ForgetSameServerAsync(DbContext context)
    {
        if (context.Model.FindEntityType(typeof(AppLinkSource)) is not null)
        {
            await context.Set<AppLinkSource>()
                .ExecuteUpdateAsync(set => set.SetProperty(source => source.SameServerLinkId, (Guid?)null), CancellationToken.None);
        }
    }

    public static async Task ResetAsync(DbContext context, DateTime occurredUtc)
    {
        var none = CancellationToken.None;
        if (context.Model.FindEntityType(typeof(AppLinkSource)) is not null)
        {
            await context.Set<AppLinkSource>().ExecuteDeleteAsync(none);
        }

        if (context.Model.FindEntityType(typeof(AppLinkSharedSection)) is not null)
        {
            await context.Set<AppLinkSharedSection>().ExecuteDeleteAsync(none);
        }

        if (context.Model.FindEntityType(typeof(LlmProviderSetting)) is not null)
        {
            await context.Set<LlmProviderSetting>().Where(provider => provider.IsShared).ExecuteDeleteAsync(none);
        }

        if (context.Model.FindEntityType(typeof(AppLinkClient)) is not null)
        {
            await context.Set<AppLinkClient>()
                .Where(client => client.State == AppLinkClientState.Waiting)
                .ExecuteDeleteAsync(none);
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
