// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Who may call a writing route while <see cref="KcHostingOptions.FrameOrigins"/> is set. <see cref="Ordinary"/>: the frame and the app's
/// own page. <see cref="OwnPage"/>: the app's own page alone (<see cref="KcOwnPage"/>);
/// it counts for reading too, and a browser names no <c>Origin</c> when it reads, so what shows a secret is a <c>POST</c>. <see cref="Program"/>: a tool, device or server
/// that sends no <c>Origin</c>; never the frame.
/// </summary>
public enum KcWriteKind
{
    Ordinary,
    OwnPage,
    Program,
}
