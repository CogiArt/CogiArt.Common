// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore.Storage;
using CogiArt.Common.Api.Llm.Settings;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// The linked app's link row and the rows a copy changes. Everything changed on tracked rows is stored by one <see cref="SaveAsync"/>,
/// which is one transaction: an interrupted copy changes nothing.
/// </summary>
public interface IAppLinkLinkedStore
{
    /// <summary>The link row, untracked.</summary>
    Task<AppLinkSource?> ReadAsync(CancellationToken cancellationToken);

    /// <summary>The link row, tracked, after forgetting earlier tracked rows.</summary>
    Task<AppLinkSource?> OpenAsync(CancellationToken cancellationToken);

    /// <summary>Providers and models, tracked or thrown away after use.</summary>
    Task<AppLinkLocalSettings> LoadAsync(bool tracked, CancellationToken cancellationToken);

    void Add(AppLinkSource source);

    void Add(IEnumerable<LlmProviderSetting> providers, IEnumerable<LlmModelSetting> models);

    /// <summary>One transaction around several saves; the saves of this store join it.</summary>
    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken);

    void Remove(AppLinkSource source);

    void Remove(IEnumerable<LlmProviderSetting> providers, IEnumerable<LlmModelSetting> models);

    /// <summary>Saves the changes and drops every copy of the shared sections, both or neither.</summary>
    Task SaveWithoutSharedAsync(CancellationToken cancellationToken);

    Task SaveAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Saves and makes a model the only default, in one transaction: the old default is cleared first, as the table allows one.
    /// </summary>
    Task SaveWithDefaultAsync(LlmModelSetting newDefault, CancellationToken cancellationToken);

    /// <returns>True while the database is older than the program</returns>
    Task<bool> HasPendingMigrationsAsync(CancellationToken cancellationToken);

    /// <returns>False on a database from before the attested link</returns>
    Task<bool> KnowsAttestationAsync(CancellationToken cancellationToken);
}
