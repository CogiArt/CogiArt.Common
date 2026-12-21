// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Atrium;

/// <summary>
/// Recovery key section of the registry. Only the public half and its fingerprint are ever stored.
/// </summary>
/// <param name="State">missing or confirmed.</param>
/// <param name="Id">Fingerprint of the key, null while missing.</param>
/// <param name="PublicKey">Public half used to wrap safety backups, null while missing.</param>
public sealed record AtriumRecoveryKeyInfo(AtriumRecoveryKeyState State, string? Id = null, string? PublicKey = null);
