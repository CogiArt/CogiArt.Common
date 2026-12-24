// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Files;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.LocalApps;

/// <summary>
/// This app's own state file (<see cref="KcLocalAppOptions.Name"/>, local mode only). When the state cannot be read or written the file
/// goes: no file means "not known", never "no owner". Never throws.
/// </summary>
/// <param name="scopes">Opens a scope for the owner lookup</param>
/// <param name="options">The name, the address and the folder</param>
/// <param name="logger">Receives a failure</param>
public sealed class LocalAppStateFile(
    IServiceScopeFactory scopes, IOptions<CogiArtCommonOptions> options, ILogger<LocalAppStateFile> logger) : IDisposable
{
    private const string TemporarySuffix = ".tmp";

    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>The full path; null when the app writes none.</summary>
    public string? FullPath =>
        options.Value is { Hosting.IsServer: false, LocalApp: { Name: { } name } local } && LocalAppStateFolder.Of(local) is { } folder
            ? Path.Combine(folder, name + LocalAppStateFolder.Extension)
            : null;

    /// <summary>Writes what is true now. An app with a sign-in of its own calls it whenever its owner is set up, reset or handed over.</summary>
    public async Task RefreshAsync()
    {
        if (FullPath is not { } path)
        {
            return;
        }

        await _gate.WaitAsync(CancellationToken.None);
        try
        {
            await WriteAsync(path);
        }
        catch (Exception exception)
        {
            KcRedirectPage.Remove(path);
            logger.LogWarning("The state file of this app could not be written ({ExceptionType}); other apps on this computer do not know its state", exception.GetType().Name);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();

    private async Task WriteAsync(string path)
    {
        bool hasOwner;
        await using (var scope = scopes.CreateAsyncScope())
        {
            hasOwner = await scope.ServiceProvider.GetRequiredService<ILocalAppOwner>().HasOwnPasswordAsync(CancellationToken.None);
        }

        if (!KcRedirectPage.HasOwnFolder(path))
        {
            throw new UnauthorizedAccessException();
        }

        var local = options.Value.LocalApp;
        var state = new LocalAppState
        {
            Version = LocalAppState.CurrentVersion, App = local.Name!, Address = local.NormalizedAddress!, HasOwner = hasOwner,
        };
        var temporary = path + TemporarySuffix;
        File.Delete(temporary);
        // With the rights of its folder: it holds no secret, and the file of a service is read by the user's account.
        await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await JsonSerializer.SerializeAsync(stream, state, LocalAppStateFolder.Json);
        }

        File.Move(temporary, path, overwrite: true);
    }
}
