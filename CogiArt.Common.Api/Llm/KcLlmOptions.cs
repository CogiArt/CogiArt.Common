// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace CogiArt.Common.Api.Llm;

/// <summary>
/// The language-model settings an app gives the library: whether it uses the LLM area at all, the tasks it lets the owner give their own model, the purpose its stored
/// provider keys are protected under (no default: the app names its own, and the start fails without one), whether the provider
/// settings are locked, the DeepSeek thinking switch and whether a key may travel over plain http to another machine.
/// </summary>
/// <param name="Enabled">True when the app uses the LLM area (its services, endpoints and tables); off by default, so an app that
/// uses only the speech area needs no Data Protection, no secret purpose and no LLM tables. Set it in the <c>AddCogiArtCommon</c>
/// callback: the area is registered from it, and <c>MapCogiArtCommonLlm</c> refuses to map without it</param>
/// <param name="CountDailyUsage">True to count the model calls of the factory per day (tokens and calls, no content); off by
/// default. It needs the table: <c>CogiArtCommonAreas.LlmDailyUsage</c> and a migration of the app. Set it in the
/// <c>AddCogiArtCommon</c> callback</param>
/// <param name="Tasks">The app's tasks (kebab-case keys, at most <see cref="LlmTaskKeys.MaxKeyLength"/> characters, each once)</param>
/// <param name="ProviderSettingsLocked">True when the owner may not add, change, discover or delete providers</param>
/// <param name="SecretPurpose">The Data Protection purpose of the stored keys; the app keeps its existing one</param>
/// <param name="DeepSeekDisableThinking">True to send DeepSeek <c>thinking: disabled</c> on every call</param>
/// <param name="AllowKeyOverPlainHttp">True to allow a provider over plain http to another machine also when a key is involved
/// (for a keyed gateway in the LAN without TLS); false keeps the rule "a key goes only over https or to this machine"</param>
/// <param name="MaxResponseBytes">The most bytes the model client takes of one answer (default 2 MB): a longer answer, buffered or
/// streamed, ends with <see cref="Clients.LlmProviderErrorTexts.ResponseTooLarge"/>; it counts the whole body, the event framing of a
/// stream included. Must be greater than zero</param>
public sealed partial class KcLlmOptions
{
    public const string InvalidTaskMessage =
        "LLM tasks must have kebab-case keys (lower-case letters and digits joined by single hyphens) of at most 50 characters, each declared once.";

    public const string CountOutsideCallbackMessage =
        "CogiArtCommonOptions.Llm.CountDailyUsage must be set in the AddCogiArtCommon callback: the count is registered from it.";

    public const string MissingSecretPurposeMessage =
        "LLM SecretPurpose must name the Data Protection purpose the app protects its stored provider keys under.";

    public const string AreaNotEnabledMessage =
        "The LLM area is not switched on: set CogiArtCommonOptions.Llm.Enabled in AddCogiArtCommon before mapping its endpoints.";

    public const string EnabledOutsideCallbackMessage =
        "CogiArtCommonOptions.Llm.Enabled must be set in the AddCogiArtCommon callback: the LLM area is registered from it.";

    public const int DefaultMaxResponseBytes = 2 * 1024 * 1024;

    public const string InvalidMaxResponseBytesMessage = "LLM MaxResponseBytes must be greater than zero.";

    public bool Enabled { get; set; }

    public bool CountDailyUsage { get; set; }

    public IList<KcLlmTask> Tasks { get; set; } = [];

    public bool ProviderSettingsLocked { get; set; }

    public string SecretPurpose { get; set; } = string.Empty;

    public bool DeepSeekDisableThinking { get; set; }

    public bool AllowKeyOverPlainHttp { get; set; }

    public int MaxResponseBytes { get; set; } = DefaultMaxResponseBytes;

    /// <summary>True when every task key has the kebab-case shape, is at most <see cref="LlmTaskKeys.MaxKeyLength"/> characters long and is declared once.</summary>
    /// <param name="tasks">The declared tasks</param>
    public static bool AreTasksValid(IEnumerable<KcLlmTask> tasks)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var task in tasks)
        {
            if (task is null
                || string.IsNullOrEmpty(task.Key)
                || task.Key.Length > LlmTaskKeys.MaxKeyLength
                || !KeyShape().IsMatch(task.Key)
                || !keys.Add(task.Key))
            {
                return false;
            }
        }

        return true;
    }

    [GeneratedRegex(LlmTaskKeys.KeyPattern, RegexOptions.CultureInvariant)]
    private static partial Regex KeyShape();
}