// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Settings;

/// <summary>
/// The result of a provider write and whether the provider's endpoint now points to another scheme, host or port (or to an endpoint
/// of its own for a new provider): the endpoint then hands this to the app's audit, the service never calls it itself.
/// </summary>
/// <param name="Result">What became of the write</param>
/// <param name="EndpointChanged">True when the write was stored and the messages go to a new endpoint from now on</param>
public sealed record LlmProviderWriteOutcome<T>(T Result, bool EndpointChanged);
