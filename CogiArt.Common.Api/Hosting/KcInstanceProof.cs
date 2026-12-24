// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.Hosting;

/// <summary>The answer of the identity ping. The property name is fixed: the desktop shell reads it.</summary>
internal sealed record KcInstanceProof([property: JsonPropertyName("proof")] string Proof);
