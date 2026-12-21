// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Clients;

/// <summary>
/// Thrown when a provider's answer is larger than the cap of its client (<see cref="KcLlmOptions.MaxResponseBytes"/> for the model
/// client). Its message is always <see cref="LlmProviderErrorTexts.ResponseTooLarge"/>, never a word of the answer. It is no
/// <see cref="IOException"/> (the HTTP content would wrap it) and no <see cref="InvalidOperationException"/> (a provider's own retry on
/// a refused request would fetch the answer again), and it is not transient, so a stream reader does not retry it.
/// </summary>
public sealed class LlmResponseTooLargeException() : Exception(LlmProviderErrorTexts.ResponseTooLarge);
