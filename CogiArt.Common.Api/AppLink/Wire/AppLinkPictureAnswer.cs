// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Wire;

/// <summary>
/// The plain answer of the profile picture section: its state and, for <see cref="AppLinkAnswerStates.Content"/>, the picture. A
/// source without a picture answers content with none.
/// </summary>
public sealed class AppLinkPictureAnswer
{
    public string State { get; init; } = string.Empty;

    public string? ContentTag { get; init; }

    public byte[]? Picture { get; init; }
}
