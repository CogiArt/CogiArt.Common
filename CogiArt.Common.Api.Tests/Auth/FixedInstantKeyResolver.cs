// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.KeyManagement.Internal;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The framework's default-key resolution evaluated at a fixed moment instead of the wall clock, so the committed test key ring picks
/// the same default key (or fallback key) today and in any later year.
/// </summary>
/// <param name="inner">The framework resolver that holds the real selection rules</param>
/// <param name="instant">The moment every resolution is evaluated at</param>
internal sealed class FixedInstantKeyResolver(IDefaultKeyResolver inner, DateTimeOffset instant) : IDefaultKeyResolver
{
    public DefaultKeyResolution ResolveDefaultKeyPolicy(DateTimeOffset now, IEnumerable<IKey> allKeys) =>
        inner.ResolveDefaultKeyPolicy(instant, allKeys);
}
