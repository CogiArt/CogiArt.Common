// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Demo.Api.DemoMcp;

/// <summary>
/// One note of the demo's in-memory note list, which the demo MCP tools read and delete.
/// </summary>
/// <param name="Id">The note's number</param>
/// <param name="Text">The note's text</param>
public sealed record DemoNote(int Id, string Text);
