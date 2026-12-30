// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core.Notices;

/// <summary>What the owner is told about. An app may store the number: never renumber.</summary>
public enum OwnerSecurityNoticeKind
{
    /// <summary>At the source: another app connected. The name is the one the app gave; it is not proven.</summary>
    AppConnected = 0,

    /// <summary>At the linked app: root connected it with a source. The name is the one of the source.</summary>
    ConnectedToHouse = 1,

    /// <summary>At the linked app: the source moved an AI service to another address. The name is the one of the service.</summary>
    AiAddressChanged = 2,

    /// <summary>
    /// At a linked app with sessions of its own: at the source the password, the authenticator or the recovery codes were changed, or
    /// the owner signed out everywhere; it is not known which. The name is the one of the source.
    /// </summary>
    HouseCredentialsChanged = 3,

    /// <summary>At a linked app with sessions of its own: the source has not answered for about an hour. The name is the one of the source.</summary>
    HouseUnreachable = 4,

    /// <summary>At a linked app with sessions of its own: the source answers again. The name is the one of the source.</summary>
    HouseReachableAgain = 5,

    /// <summary>
    /// At a linked app with sessions of its own: the connection was ended at the source, not in this app. The name is the one of the source.
    /// </summary>
    HouseLinkEnded = 6,

    /// <summary>
    /// At a linked app with sessions of its own: the source answers, but for about an hour it has no longer said whether the owner's
    /// credentials there changed, which it did before. The name is the one of the source.
    /// </summary>
    HouseCredentialsNotNamed = 7,

    /// <summary>The owner's passkeys got a new one. The name is the one given to the passkey.</summary>
    PasskeyAdded = 8,

    /// <summary>A passkey was removed, by the owner or on a way back in. The name is the one given to the passkey.</summary>
    PasskeyRemoved = 9,

    /// <summary>
    /// In the house: a shorter time for keeping conversations started to wait. The name is the chosen number of days. The notice stays
    /// when the value is taken back.
    /// </summary>
    ConversationRetentionShortened = 10,

    /// <summary>The owner's password was changed. The name counts how often since the notice before was seen, as for the four below.</summary>
    PasswordChanged = 11,

    /// <summary>The authenticator was set up anew or removed.</summary>
    AuthenticatorChanged = 12,

    /// <summary>New recovery codes replaced the old ones.</summary>
    RecoveryCodesRenewed = 13,

    /// <summary>At a linked app: a link was created that opens it once while the house cannot sign the owner in.</summary>
    EmergencyLinkCreated = 14,

    /// <summary>At a linked app: it was opened with such a link.</summary>
    EmergencyLinkUsed = 15,
}
