// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;

namespace CogiArt.Common.Api.AppLink.SameMachine;

/// <summary>The question of one fetch: the name of the file written for it. Disposing removes the file.</summary>
/// <param name="id">The file's name, which travels to the source</param>
/// <param name="secret">The file's secret, which never travels</param>
/// <param name="path">The file</param>
internal sealed class AppLinkSameMachineChallenge(string id, byte[] secret, string path) : IDisposable
{
    internal string Id { get; } = id;

    /// <param name="linkId">The link the fetch belongs to</param>
    /// <param name="proof">What the source answered</param>
    internal bool Accepts(Guid linkId, string? proof) =>
        proof is not null && CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(proof), Encoding.UTF8.GetBytes(AppLinkSameMachineProof.Of(secret, linkId, Id)));

    public void Dispose()
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
