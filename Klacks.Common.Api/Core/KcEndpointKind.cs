// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Core;

/// <summary>
/// What an endpoint of the library does, so the including app can attach its own policy, request header check or lock to each kind:
/// reading, an ordinary write, a write that carries a secret (an API key) and a removal.
/// </summary>
public enum KcEndpointKind
{
    Read,
    Write,
    SecretWrite,
    Destructive,
}
