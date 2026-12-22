// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm;

/// <summary>
/// The keys and texts of the refusals the LLM routes add themselves, and the problem titles of the provider lock and of a change to what a linked source manages. Like every rule text
/// of the library they name the field and the rule only and never repeat a submitted value.
/// </summary>
public static class LlmErrorTexts
{
    public const string EndpointNotAllowed = "The field BaseUrl is not an allowed endpoint.";
    public const string NameEmptyAfterCleaning = "The field ProviderName is empty after cleaning.";
    public const string BodyKey = "$";
    public const string BodyNotValid = "The body is not a valid JSON request.";
    public const string LimitKey = "Limit";
    public const string LimitOutOfRange = "The field Limit must be a whole number from 1 to 100.";
    public const string ProviderSettingsLockedTitle = "providerSettingsLocked";
    public const string ManagedElsewhereTitle = "llmManagedElsewhere";
    public const string ProviderChangedTitle = "llmProviderChanged";
}
