// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Linked;

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>The owner of an app with sessions of its own.</summary>
/// <param name="app">The app's sessions</param>
public sealed class EmergencyLinkAppOwner(ISignInAppSessions app) : IEmergencyLinkOwner
{
    public const string NotSupported = "This app cannot hold the session of an emergency link.";

    public async Task<string?> RefusalAsync() =>
        !app.AcceptsEmergencyLink ? NotSupported
        : !await app.OwnerComesFromHouseAsync(CancellationToken.None) ? EmergencyLinkCreation.NotAtHouse
        : await app.OwnerStampAsync(CancellationToken.None) is null ? EmergencyLinkCreation.NoOwner
        : null;
}
