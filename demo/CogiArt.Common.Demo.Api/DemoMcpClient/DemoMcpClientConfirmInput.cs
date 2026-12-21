// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Demo.Api.DemoMcpClient;

/// <summary>
/// The owner's answer to a waiting call: the run, the waiting call and whether the owner said yes.
/// </summary>
public sealed record DemoMcpClientConfirmInput(Guid RunId, Guid PendingId, bool Confirm);
