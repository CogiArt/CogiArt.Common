// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// The body of the pairing call: the code as shown to the owner and the client's own description of itself.
/// </summary>
/// <param name="Code">The pairing code, in any case, with or without the separator</param>
/// <param name="Name">The client's name for itself (one line, at most 60 characters)</param>
/// <param name="Os">The platform word, or null; an unknown word is stored as unknown</param>
/// <param name="Arch">The processor word, or null; an unknown word is stored as unknown</param>
public sealed record DevicePairRequest(string? Code, string? Name, string? Os, string? Arch)
{
    public override string ToString() => nameof(DevicePairRequest);
}
