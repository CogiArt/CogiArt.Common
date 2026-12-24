// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Sessions;

/// <summary>
/// Asks the house about a session it opened, without waiting for the next regular question. An app that has it takes the owner's proof
/// from the house: right before a sensitive step the answer decides, so an owner signed out there does nothing more here.
/// </summary>
public interface IHouseSessionCheck
{
    Task<HouseSessionState> AskNowAsync(Guid sessionId, CancellationToken cancellationToken);
}
