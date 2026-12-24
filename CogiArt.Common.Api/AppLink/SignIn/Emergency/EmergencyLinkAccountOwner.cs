// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>The owner of the library's Auth area.</summary>
/// <param name="owners">Reads the owner row</param>
/// <param name="options">The setting of the sign-in at the house</param>
public sealed class EmergencyLinkAccountOwner(IOwnerAccountRepository owners, IOptions<CogiArtCommonOptions> options) : IEmergencyLinkOwner
{
    public async Task<string?> RefusalAsync()
    {
        var owner = await owners.FindAsync(CancellationToken.None);
        return !options.Value.Auth.SignsInAtHouse(owner) ? EmergencyLinkCreation.NotAtHouse : owner is null ? EmergencyLinkCreation.NoOwner : null;
    }
}
