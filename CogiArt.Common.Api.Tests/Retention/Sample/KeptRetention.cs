// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Tests.Retention.Sample;

public sealed class KeptRetention
{
    public int Id { get; set; }

    public byte[] Content { get; set; } = [];
}
