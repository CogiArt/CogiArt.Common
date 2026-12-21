// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Authentication;

namespace CogiArt.Common.Api.Devices.Auth;

/// <summary>
/// The options of the device token scheme; it has none of its own (its settings are in <see cref="KcDevicesOptions"/>).
/// </summary>
public sealed class DeviceTokenSchemeOptions : AuthenticationSchemeOptions;
