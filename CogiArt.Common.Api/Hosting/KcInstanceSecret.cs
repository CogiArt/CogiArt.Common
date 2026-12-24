// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using CogiArt.Common.Api.Core.Files;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// A random secret of one start, written as lower-case hex into <c>instance-secret</c> below the app's data folder, readable by the
/// current user only. The desktop shell reads the file and asks the app to prove it knows the secret, so a foreign program that took the
/// port first cannot pose as the app.
/// </summary>
/// <param name="dataFolder">The app's data folder</param>
internal sealed class KcInstanceSecret(string dataFolder)
{
    internal const string FileName = "instance-secret";

    private const int SecretBytes = 32;
    private const string TemporarySuffix = ".tmp";

    private readonly byte[] _secret = RandomNumberGenerator.GetBytes(SecretBytes);

    /// <summary>Writes the secret into the file, replacing the one of an earlier start.</summary>
    internal void Publish()
    {
        var path = Path.Combine(Path.GetFullPath(dataFolder), FileName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + TemporarySuffix;
        File.Delete(temporary);
        using (var stream = KcUserOnly.CreateFile(temporary))
        {
            stream.Write(Encoding.ASCII.GetBytes(Convert.ToHexStringLower(_secret)));
        }

        File.Move(temporary, path, overwrite: true);
    }

    /// <returns>The lower-case hex HMAC-SHA256 of the nonce under the secret</returns>
    internal string Prove(byte[] nonce) => Convert.ToHexStringLower(HMACSHA256.HashData(_secret, nonce));
}
