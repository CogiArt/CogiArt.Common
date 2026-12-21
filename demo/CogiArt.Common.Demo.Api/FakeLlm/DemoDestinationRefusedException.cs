// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Demo.Api.FakeLlm;

/// <summary>
/// The demo refused a request of the LLM area because its destination is not this machine.
/// </summary>
public sealed class DemoDestinationRefusedException() : HttpRequestException("The demo only calls language models on this machine.");
