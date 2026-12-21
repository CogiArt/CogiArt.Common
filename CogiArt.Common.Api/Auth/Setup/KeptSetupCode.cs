// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Setup;

/// <summary>
/// A setup code read back from its file at the start, with the time it was written. Its string form names the type only.
/// </summary>
/// <param name="code">The code without separators</param>
/// <param name="issuedUtc">The file's last write time</param>
internal sealed class KeptSetupCode(string code, DateTimeOffset issuedUtc)
{
    public string Code { get; } = code;

    public DateTimeOffset IssuedUtc { get; } = issuedUtc;

    public override string ToString() => nameof(KeptSetupCode);
}