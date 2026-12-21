// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Settings;

/// <summary>
/// The models the model update prefers, per provider id and in order of preference, when it picks a default model because none is set
/// (DeepSeek's current chat model, then its older one); a listed id the provider no longer offers is simply never picked. Ids are
/// compared without regard to case.
/// </summary>
public static class RecommendedLlmModels
{
    private const string DeepSeekCurrentChatModel = "deepseek-flash";
    private const string DeepSeekLegacyChatModel = "deepseek-chat";

    public static IReadOnlyDictionary<string, IReadOnlyList<string>> ByProvider { get; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            [LlmProviderIds.DeepSeek] = [DeepSeekCurrentChatModel, DeepSeekLegacyChatModel],
        };
}