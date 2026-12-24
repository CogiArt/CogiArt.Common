// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>Calls the app while it starts: it listens already, and the steps registered after this one have not run.</summary>
/// <param name="file">The file whose existence is noted</param>
/// <param name="call">The call to make</param>
internal sealed class EarlyCallProbe(string file, Func<WebApplication, Task<HttpResponseMessage>> call) : IHostedLifecycleService
{
    public WebApplication App { get; set; } = null!;

    public bool FileExisted { get; private set; }

    public HttpStatusCode Status { get; private set; }

    public async Task StartedAsync(CancellationToken cancellationToken)
    {
        FileExisted = File.Exists(file);
        Status = (await call(App)).StatusCode;
    }

    public Task StartingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
