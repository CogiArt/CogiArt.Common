// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Endpoints;

/// <summary>
/// What a paired device learns about itself: its id, owner and scope (a check that its token still works).
/// </summary>
public sealed record DeviceSelfSummary(Guid DeviceId, int OwnerId, string Scope);
