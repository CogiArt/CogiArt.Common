// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Providers;

public class LLMProviderResponse
{
    public string Content { get; set; } = string.Empty;
    public List<LLMFunctionCall> FunctionCalls { get; set; } = new();
    public LLMUsage Usage { get; set; } = new();
    public bool Success { get; set; } = true;
    /// <summary>
    /// Failure text for the caller. It can carry the provider's own error message, which may echo request content,
    /// so the value must not be logged, stored or returned to a client.
    /// </summary>
    public string? Error { get; set; }

    /// <summary>
    /// True when the model wrote reasoning but no content and no tool call. Content is empty in that
    /// case: reasoning is never surfaced as the answer. Proves the model answered (reasoning only), which
    /// the pre-flight ping accepts as reachable.
    /// </summary>
    public bool ReasoningWithoutContent { get; set; }

    /// <summary>
    /// True when the provider stopped because the output-token limit was reached, so the content may be
    /// empty or cut off. Set by providers that report a finish reason; false otherwise.
    /// </summary>
    public bool OutputTruncated { get; set; }

    /// <summary>
    /// Tokens the model spent on internal reasoning, when the provider reports them; 0 otherwise.
    /// </summary>
    public int ReasoningTokens { get; set; }

    /// <summary>
    /// How many codes in <see cref="Content"/> stand for nothing, when personal values were replaced in the request; 0 otherwise. An app
    /// that takes the content as data treats an answer with one as unusable. The codes in a tool call are marked at the call.
    /// </summary>
    public int UnknownPseudonyms { get; set; }

    /// <summary>
    /// How many personal values were replaced in the message and the history of the request, not in its system texts; 0 for a model
    /// that is not masked. The model saw codes there, so an app must not ask it whether the message holds anything personal.
    /// </summary>
    public int MaskedInMessage { get; set; }

    /// <summary>
    /// True when the request was not sent because the values to replace are not known yet, those of the app or those of the house. It is
    /// no failure of the model: the same request can go out once the values are read.
    /// </summary>
    public bool ValuesUnknown { get; set; }
}