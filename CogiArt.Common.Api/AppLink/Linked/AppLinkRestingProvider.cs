// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <param name="ProviderId">The provider that rests</param>
/// <param name="Name">Its name</param>
/// <param name="Host">Scheme, host and port it points to now; sent back to confirm</param>
public sealed record AppLinkRestingProvider(string ProviderId, string Name, string Host);
