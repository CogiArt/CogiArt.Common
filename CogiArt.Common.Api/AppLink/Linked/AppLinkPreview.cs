// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>What "use these" would do; <see cref="ContentTag"/> is sent back with it.</summary>
public sealed record AppLinkPreview(string ContentTag, string SourceName, string SourceAddress, AppLinkNotes Notes);
