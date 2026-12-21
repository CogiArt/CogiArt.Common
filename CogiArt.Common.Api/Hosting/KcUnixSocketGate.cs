// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Closed until the start check has verified the Unix sockets after binding (<see cref="KcUnixSocketCheck"/>); while closed, the server
/// mode answers every request with 503 before anything else runs, so no request is served through a socket whose mode is not yet
/// checked.
/// </summary>
public sealed class KcUnixSocketGate
{
    private int _open;

    public bool IsOpen => Volatile.Read(ref _open) != 0;

    public void Open() => Volatile.Write(ref _open, 1);
}
