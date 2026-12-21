// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Endpoints;

/// <summary>
/// The keys and texts of the refusals of the Devices routes; they name the field and the rule, never a submitted value. The 403 and 409
/// answers carry one of the fixed titles, so a client can tell them apart without parsing prose.
/// </summary>
public static class DevicesEndpointTexts
{
    public const string BodyKey = "$";
    public const string BodyNotValid = "The body is not a valid JSON request.";
    public const string LabelKey = "Label";
    public const string LabelNotValid = "The field Label must be at most 40 characters without control or format characters.";
    public const string ScopeKey = "Scope";
    public const string ScopeNotValid = "The field Scope must be one of the scopes the app declares.";
    public const string NameKey = "Name";
    public const string NameNotValid = "The field Name must be 1 to 60 characters without control or format characters.";
    public const string CodeInvalid = "CodeInvalid";
    public const string OriginRefused = "OriginRefused";
    public const string TooManyDevices = "TooManyDevices";
    public const string AddressUnknown = "AddressUnknown";
    public const string NoStore = "no-store";
}
