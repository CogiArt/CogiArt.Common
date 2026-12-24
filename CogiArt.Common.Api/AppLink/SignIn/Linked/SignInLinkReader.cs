// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.AppLink.Linked;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>Reads the link row for the sign-in.</summary>
/// <param name="store">The link row</param>
/// <param name="protector">Opens its secrets</param>
public sealed class SignInLinkReader(IAppLinkLinkedStore store, AppLinkSecretProtector protector)
{
    public Task<AppLinkSource?> ReadAsync(CancellationToken cancellationToken) => store.ReadAsync(cancellationToken);

    /// <returns>Null when this app is not linked, the link is revoked or its secrets cannot be opened</returns>
    public SignInActiveLink? Open(AppLinkSource? source)
    {
        if (source?.State is not (AppLinkLinkState.Preview or AppLinkLinkState.Active))
        {
            return null;
        }

        var token = protector.Unprotect(source.ProtectedToken);
        var key = protector.Unprotect(source.ProtectedLinkKey);
        return token is null || key is null
            ? null
            : new SignInActiveLink
            {
                LinkId = source.LinkId, Name = source.SourceName, Address = source.SourceAddress, Token = Encoding.UTF8.GetString(token), Key = key,
                SameServer = source.SameServerLinkId == source.LinkId,
            };
    }
}
