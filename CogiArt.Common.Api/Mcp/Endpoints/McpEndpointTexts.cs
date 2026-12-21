// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Endpoints;

/// <summary>
/// The keys and texts of the refusals of the token routes; they name the field and the rule, never a submitted value.
/// </summary>
public static class McpEndpointTexts
{
    public const string BodyKey = "$";
    public const string BodyNotValid = "The body is not a valid JSON request.";
    public const string LabelKey = "Label";
    public const string LabelNotValid = "The field Label must be 1 to 60 characters without control characters.";
    public const string ScopeKey = "Scope";
    public const string ScopeNotValid = "The field Scope must be one of the scopes the app declares.";
    public const string ConfirmationKey = "Confirmation";
    public const string ConfirmationMissing = "This scope needs the owner's explicit confirmation (confirmed: true).";
}
