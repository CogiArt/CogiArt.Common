// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Endpoints;

/// <summary>
/// The body of a pairing code request.
/// </summary>
/// <param name="Label">The owner's name for the device to come, or null</param>
/// <param name="Scope">The scope the device gets, or null for the default scope</param>
public sealed record DeviceCodeInput(string? Label, string? Scope);
