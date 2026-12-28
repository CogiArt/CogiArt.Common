// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm;

/// <summary>
/// What the operator of the installation decided about the AI settings.
/// </summary>
/// <param name="ProviderSettingsLocked">True when the AI provider settings of this installation are locked</param>
/// <param name="AllowKeyOverPlainHttp">True when the app lets a key go over plain http to another machine
/// (<c>Llm.AllowKeyOverPlainHttp</c>); the UI's address rule follows it</param>
/// <param name="ProofPerChange">True when removing a provider takes its own proof, so the UI needs no question before it</param>
public sealed record LlmAdministrationSummary(bool ProviderSettingsLocked, bool AllowKeyOverPlainHttp, bool ProofPerChange);
