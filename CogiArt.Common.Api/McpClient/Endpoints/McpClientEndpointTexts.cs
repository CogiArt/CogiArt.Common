// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Endpoints;

/// <summary>
/// The problem keys and texts of the McpClient routes (English, fixed; the UI maps the keys to its own texts).
/// </summary>
public static class McpClientEndpointTexts
{
    public const string BodyKey = "$";
    public const string BodyNotValid = "The body is not a valid JSON request.";
    public const string KeyKey = "Key";
    public const string KeyNotValid = "The field Key must be 1 to 12 lowercase letters or digits, starting with a letter.";
    public const string KeyTaken = "The key is already used by another connection.";
    public const string NameKey = "Name";
    public const string NameNotValid = "The field Name must be 1 to 60 characters without control or format characters.";
    public const string BaseUrlKey = "BaseUrl";
    public const string BaseUrlNotValid = "The field BaseUrl must be an absolute http or https address without user, query or fragment.";
    public const string BaseUrlNotLoopback = "An http address must point to this computer (localhost or a loopback address).";
    public const string HostNotAllowed = "An https address must use a host the app allows.";
    public const string HttpNotOnServer = "On a server an address must start with https.";
    public const string BaseUrlIsSelf = "The address is this app itself.";
    public const string TokenKey = "Token";
    public const string TokenNotValid = "The field Token must be 8 to 4096 visible characters.";
    public const string TokenExpiresUtcKey = "TokenExpiresUtc";
    public const string TokenExpiresUtcNotValid = "The end of a token must be a moment in UTC that is not past.";
    public const string PageKey = "page";
    public const string PageNotValid = "The page must be at least 1 and the page size 1 to 100.";
    public const string TooManyConnections = "TooManyConnections";
    public const string ToolChangedMeanwhile = "ToolChangedMeanwhile";
    public const string PolicyKey = "Policy";
    public const string PolicyNotAllowed = "Allowed is only possible for a tool that says it only reads and destroys nothing.";
    public const string ToolNotAcceptable = "A tool that is gone or unusable cannot be accepted.";
}
