// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Core.Outbound;
using CogiArt.Common.Api.Llm.Providers;

namespace CogiArt.Common.Api.Llm.Clients;

/// <summary>
/// The fixed English texts a provider error is reported with. An upstream error body can echo the key, the prompt or account data,
/// so its own words never leave the client: a known marker in the body picks one of these texts, otherwise the HTTP status does;
/// any other failure is reported by its type only.
/// </summary>
public static class LlmProviderErrorTexts
{
    public const string InsufficientCredits = "Insufficient credits. Please add funds to your account.";
    public const string ModelNotAvailable = "Model not available for your account.";
    public const string ContextTooLong = "Message too long. Please reduce the text length.";
    public const string ToolChoiceUnsupported = "The model " + LLMProviderErrorMarkers.ToolChoiceUnsupported + ".";
    public const string InvalidApiKey = "Invalid API key";
    public const string PaymentRequired = "Payment required";
    public const string RateLimitExceeded = "Rate limit exceeded";
    public const string NotFound = "Model or endpoint not found";
    public const string Rejected = "The provider rejected the request";
    public const string AccessDenied = "The provider refused access";
    public const string ServerError = "The provider had an internal error";
    public const string ResponseTooLarge = "The provider's answer is larger than allowed";

    private const int FirstServerErrorStatus = 500;

    /// <summary>
    /// The text a failed request is reported with: the library's own message of a provider error answer, the fixed text of the outbound
    /// address guard's refusal (<see cref="KcOutboundAddressRefusedException.RefusedMessage"/>), otherwise only the type of the failure,
    /// because the message of a parser or transport exception can quote the provider's answer.
    /// </summary>
    /// <param name="exception">The failure of a request</param>
    public static string ForException(Exception exception) => exception switch
    {
        LLMProviderHttpException or LlmResponseTooLargeException => exception.Message,
        _ when KcOutboundAddressRefusedException.IsIn(exception) => KcOutboundAddressRefusedException.RefusedMessage,
        _ => $"Request failed ({exception.GetType().Name})",
    };

    /// <summary>The fixed text for an error status without a known marker in the body.</summary>
    /// <param name="statusCode">The HTTP status of the provider's answer</param>
    public static string ForStatus(HttpStatusCode statusCode) => statusCode switch
    {
        HttpStatusCode.Unauthorized => InvalidApiKey,
        HttpStatusCode.PaymentRequired => PaymentRequired,
        HttpStatusCode.TooManyRequests => RateLimitExceeded,
        HttpStatusCode.NotFound => NotFound,
        HttpStatusCode.BadRequest => Rejected,
        HttpStatusCode.Forbidden => AccessDenied,
        _ when (int)statusCode >= FirstServerErrorStatus => ServerError,
        _ => $"HTTP {(int)statusCode} error",
    };
}