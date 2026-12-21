// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The real state of the app's Data Protection key ring as the framework resolves it (<see cref="KcKeyRingCheck.StateOf(IServiceProvider)"/>).
/// </summary>
/// <param name="Persisted">True when the keys survive a restart (a repository the app set, or a file or registry default of the framework)</param>
/// <param name="ProtectedAtRest">True when the stored keys are encrypted (an encryptor the app set, or the framework's DPAPI default on Windows)</param>
public sealed record KcKeyRingState(bool Persisted, bool ProtectedAtRest);
