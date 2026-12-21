// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// How the app is reached: <see cref="Local"/> (the default) is the owner's own computer, unchanged; <see cref="Server"/> is a server
/// behind a reverse proxy, which starts only when every hosting setting is in order.
/// </summary>
public enum KcHostingMode
{
    Local = 0,
    Server = 1,
}
