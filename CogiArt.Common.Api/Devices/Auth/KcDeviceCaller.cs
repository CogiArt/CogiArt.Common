// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Auth;

/// <summary>
/// The paired device a request signed in as, read by <see cref="KcDeviceCallerReader.Read"/> on a device route.
/// </summary>
/// <param name="DeviceId">The device</param>
/// <param name="OwnerId">The owner it belongs to</param>
/// <param name="Scope">The one scope it holds</param>
public sealed record KcDeviceCaller(Guid DeviceId, int OwnerId, string Scope);
