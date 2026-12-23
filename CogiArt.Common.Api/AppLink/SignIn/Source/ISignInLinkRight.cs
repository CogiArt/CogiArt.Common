// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>Whether the owner allowed a link to be opened with the source's sign-in. No link has it by itself.</summary>
public interface ISignInLinkRight
{
    Task<bool> IsGrantedAsync(Guid linkId, CancellationToken cancellationToken);
}
