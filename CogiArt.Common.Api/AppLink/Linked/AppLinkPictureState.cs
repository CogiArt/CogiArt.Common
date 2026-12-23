// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// The linked profile picture: none, a copy of the source's, or not granted to this link, which has to be connected again to get it.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<AppLinkPictureState>))]
public enum AppLinkPictureState
{
    None,
    Present,
    ReconnectNeeded,
}
