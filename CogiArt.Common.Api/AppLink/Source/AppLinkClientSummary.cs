// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>
/// A connected app as the owner sees it. <c>RevocationDeliverable</c> is false when the link key cannot be opened any more: then a
/// revocation never reaches that app, and the owner has to change the provider keys it received. <c>SharedSections</c> are the
/// sections of shared settings the link may read. <c>AboutMeApp</c> names the app whose details of the owner this link gets.
/// <c>MaskKinds</c> are the details this app can get only to replace them, null when it is listed for none; <c>Masks</c> tells whether
/// the owner allowed it, and <c>UnconfirmedMaskKinds</c> are those an update added since, which wait for a new confirmation.
/// </summary>
public sealed record AppLinkClientSummary(
    Guid Id,
    string Label,
    AppLinkClientState State,
    DateTime CreatedUtc,
    DateTime? CodeExpiresUtc,
    DateTime? LastUsedUtc,
    DateTime? RevokedUtc,
    bool RevocationDeliverable,
    IReadOnlyList<string> SharedSections,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool SignIn = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? AboutMeApp = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? MaskKinds = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Masks = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? UnconfirmedMaskKinds = null);
