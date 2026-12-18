// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Devices.Store;

namespace Klacks.Common.Api.Devices.Service;

/// <summary>
/// One row of the device audit as the owner reads it.
/// </summary>
public sealed record DeviceEventSummary(Guid Id, DateTime OccurredUtc, DeviceEventKind Kind, Guid? DeviceId, string? DeviceName, string? IpHash);
