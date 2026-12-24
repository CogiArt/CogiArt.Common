// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;
using System.Buffers.Text;

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>Creates an emergency link, or says why this app gives none now.</summary>
/// <param name="owners">Reads the owner row</param>
/// <param name="links">Stores the link</param>
/// <param name="options">The sign-in at the house and the app's origin</param>
/// <param name="time">The clock</param>
public sealed class EmergencyLinkCreation(
    IOwnerAccountRepository owners, IEmergencyLinkRepository links, IOptions<CogiArtCommonOptions> options, TimeProvider time)
{
    public const string NotAtHouse = "The owner signs in at this app itself, so its own sign-in page is the way in.";
    public const string NoOwner = "This app has no owner yet: connect it to the house first.";
    public const string NoReturnOrigin = "This app has no return origin in its settings (AppLink:ReturnOrigin), so it cannot name its own address.";

    /// <returns>The reason why no link is given; null when one is</returns>
    public async Task<string?> RefusalAsync()
    {
        var owner = await owners.FindAsync(CancellationToken.None);
        return !options.Value.Auth.SignsInAtHouse(owner) ? NotAtHouse : owner is null ? NoOwner : ReturnOrigin is null ? NoReturnOrigin : null;
    }

    /// <param name="deliver">Takes the address before the link is stored; when it fails, no link exists</param>
    public async Task CreateAsync(Func<string, Task> deliver)
    {
        var value = SignInRandomValue.Create();
        var now = time.GetUtcNow().UtcDateTime;
        await deliver(EmergencyLinkRules.Address(ReturnOrigin!, Base64Url.EncodeToString(value)));
        await links.AddAsync(new EmergencyLink
        {
            Id = Guid.NewGuid(), ValueHash = SignInRandomValue.Hash(value), CreatedUtc = now, ExpiresUtc = now + EmergencyLinkRules.LinkLifetime,
        });
    }

    private string? ReturnOrigin => options.Value.AppLink.ReturnOriginFor(options.Value.Hosting);
}
