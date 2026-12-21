// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Providers;

/// <summary>
/// Whether a stored model can answer: <see cref="Usable"/>; <see cref="NotUsable"/> by its settings (model or provider off or gone, key
/// missing, endpoint refused); <see cref="KeyUnreadable"/> when its settings would allow it but the provider's stored key no longer
/// opens (another key ring or purpose), so the owner has to enter the key again.
/// </summary>
public enum LlmModelVerdict
{
    Usable,
    NotUsable,
    KeyUnreadable,
}
