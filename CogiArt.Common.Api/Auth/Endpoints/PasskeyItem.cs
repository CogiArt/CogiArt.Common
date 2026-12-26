// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>One passkey of the owner in the list.</summary>
public sealed record PasskeyItem(Guid Id, string Name, DateTime CreatedUtc, DateTime? LastUsedUtc);
