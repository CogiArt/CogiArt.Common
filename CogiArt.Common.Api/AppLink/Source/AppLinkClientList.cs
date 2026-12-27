// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>
/// The connected apps, why no new code can be created, if so, the sections of shared settings this app offers and whether it offers
/// the shared sign-in, which is told by its routes being mapped.
/// </summary>
public sealed record AppLinkClientList(bool Locked, bool Linked, IReadOnlyList<AppLinkClientSummary> Clients, IReadOnlyList<string> OfferedSharedSections, bool OffersSignIn = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool OwnProof = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<AboutMeAppChoice>? AppChoices = null);
