// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.LocalApps;

/// <summary>The answer of the Auth area.</summary>
/// <param name="owners">The owner row</param>
/// <param name="options">The setting that the owner signs in at the house</param>
internal sealed class LocalAppAccountOwner(IOwnerAccountRepository owners, IOptions<CogiArtCommonOptions> options) : ILocalAppOwner
{
    public async Task<bool> HasOwnPasswordAsync(CancellationToken cancellationToken) =>
        await owners.FindAsync(cancellationToken) is { } owner && !options.Value.Auth.SignsInAtHouse(owner);
}
