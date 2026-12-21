// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// Hands every category of a test host a <see cref="CapturingLogger{T}"/> that writes into one <see cref="LogCapture"/>.
/// </summary>
/// <param name="capture">Receives the entries of every logger</param>
internal sealed class CapturingLoggerProvider(LogCapture capture) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new CapturingLogger<CapturingLoggerProvider>(capture, categoryName);

    public void Dispose()
    {
    }
}
