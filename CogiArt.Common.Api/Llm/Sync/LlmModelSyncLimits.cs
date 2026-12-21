// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Sync;

/// <summary>
/// Limits of the model update. At most <see cref="MaxTestCallsPerProvider"/> test calls per provider and update keep one request short
/// (a list such as OpenRouter's holds hundreds of models); the models left untested are not stored and the next update goes on with them.
/// The log keeps the newest <see cref="LogRetentionRows"/> rows. A test call sends only <see cref="TestPrompt"/> and allows at most
/// <see cref="TestMaxOutputTokens"/> output tokens within <see cref="TestTimeoutSeconds"/>; a call that was sent but reported no usage
/// (timed out, unreadable, cancelled) counts <see cref="EstimatedTestInputTokens"/> (one token per character of the prompt, an upper
/// bound) plus <see cref="TestMaxOutputTokens"/>, which is also the estimate the budget is asked about before each call
/// (<see cref="EstimatedTestCallTokens"/>).
/// </summary>
public static class LlmModelSyncLimits
{
    public const string TestPrompt = "Reply with ok";
    public const int TestMaxOutputTokens = 5;
    public const int TestTimeoutSeconds = 15;
    public const int LargestListPage = 1000;
    public static readonly int EstimatedTestInputTokens = TestPrompt.Length;
    public static readonly int EstimatedTestCallTokens = EstimatedTestInputTokens + TestMaxOutputTokens;
    public const int MaxTestCallsPerProvider = 20;
    public const int LogRetentionRows = 200;
    public const int MinLogLimit = 1;
    public const int MaxLogLimit = 100;
    public const int DefaultLogLimit = 20;
}
